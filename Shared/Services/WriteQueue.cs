using System.Threading.Channels;
using NLog;
using SqlSugar;

namespace AppZC.Services;

/// <summary>
/// 高性能异步批量写入队列。
/// 生产者-消费者模型：调用方 Enqueue 后立即返回，后台线程攒批后在一个事务中提交。
/// 队列满时采用 DropOldest 策略 —— PLC 数据宁可丢旧不阻塞。
/// </summary>
[AddToIOC(Lifetime = LifetimeType.Singleton)]
public class WriteQueue : IDisposable
{
	private static readonly Logger Logger = LogManager.GetLogger("WriteQueue");

	private readonly Channel<WriteAction> _channel;
	private readonly SqlSugarClient _db;
	private readonly CancellationTokenSource _cts = new();
	private readonly Task _processTask;
	private bool _disposed;

	/// <param name="databaseService">DatabaseService 单例，提供共享的 SqlSugarClient</param>
	/// <param name="capacity">队列容量，超出后 DropOldest</param>
	/// <param name="batchSize">攒批条数，达到后立即提交</param>
	/// <param name="flushIntervalMs">最长等待时间，即使不满 batchSize 也会提交</param>
	public WriteQueue(DatabaseService databaseService, int capacity = 10000, int batchSize = 50, int flushIntervalMs = 100)
	{
		_db = databaseService.Client;

		var options = new BoundedChannelOptions(capacity)
		{
			FullMode = BoundedChannelFullMode.DropOldest
		};
		_channel = Channel.CreateBounded<WriteAction>(options);

		_processTask = Task.Run(() => ProcessLoop(batchSize, flushIntervalMs));
	}

	/// <summary>
	/// 异步入队一条写入操作，立即返回，不阻塞调用方。
	/// </summary>
	public async ValueTask EnqueueAsync(WriteAction action)
	{
		if (_disposed) return;

		if (!_channel.Writer.TryWrite(action))
		{
			// DropOldest 模式下 TryWrite 失败说明内部竞态（极少发生），兜底为 WaitToWriteAsync
			await _channel.Writer.WriteAsync(action, _cts.Token);
		}
	}

	/// <summary>
	/// 同步入队（fire-and-forget），适合不需要等待的场景。
	/// </summary>
	public void Enqueue(WriteAction action)
	{
		if (_disposed) return;
		_channel.Writer.TryWrite(action);
	}

	/// <summary>
	/// 后台处理循环：攒批 → 事务提交。
	/// </summary>
	private async Task ProcessLoop(int batchSize, int flushIntervalMs)
	{
		var batch = new List<WriteAction>(batchSize);

		while (await _channel.Reader.WaitToReadAsync(_cts.Token))
		{
			// 第一阶段：尽可能多读，直到 channel 空或达到 batchSize
			batch.Clear();
			while (_channel.Reader.TryRead(out var item) && batch.Count < batchSize)
			{
				batch.Add(item);
			}

			if (batch.Count == 0)
				continue;

			// 第二阶段：在事务中批量执行
			await Task.Run(() => ExecuteBatch(batch));

			// 第三阶段：如果 batch 未满，等待一小段时间看是否有更多数据到来
			if (batch.Count < batchSize)
			{
				try
				{
					await Task.Delay(flushIntervalMs, _cts.Token);
				}
				catch (OperationCanceledException)
				{
					break;
				}
			}
		}

		// 退出前清空残留
		FlushRemaining();
	}

	private void ExecuteBatch(List<WriteAction> batch)
	{
		try
		{
			_db.Ado.BeginTran();
			foreach (var action in batch)
			{
				try
				{
					action.Execute(_db);
				}
				catch (Exception ex)
				{
					Logger.Error(ex, "批量写入中单条执行失败，已跳过");
				}
			}
			_db.Ado.CommitTran();
		}
		catch (Exception ex)
		{
			Logger.Error(ex, "批量事务提交失败，已回滚 {Count} 条", batch.Count);
			try { _db.Ado.RollbackTran(); } catch { /* ignore */ }
		}
	}

	private void FlushRemaining()
	{
		var remaining = new List<WriteAction>();
		while (_channel.Reader.TryRead(out var item))
			remaining.Add(item);

		if (remaining.Count > 0)
			ExecuteBatch(remaining);
	}

	public void Dispose()
	{
		if (_disposed) return;
		_disposed = true;

		_cts.Cancel();
		_channel.Writer.Complete();

		try { _processTask.Wait(TimeSpan.FromSeconds(10)); }
		catch { /* 超时或已取消 */ }

		_cts.Dispose();
	}
}

/// <summary>
/// 写入操作委托封装 —— 将 SqlSugarClient 暴露给调用方，方便直接写 Queryable/Insertable/Updateable。
/// </summary>
public class WriteAction
{
	private readonly Action<SqlSugarClient> _action;

	public WriteAction(Action<SqlSugarClient> action)
	{
		_action = action;
	}

	public void Execute(SqlSugarClient db) => _action(db);
}
