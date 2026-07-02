using System.IO;
using System.Text.RegularExpressions;
using NLog;

namespace AppZC.Services;

/// <summary>
/// 追溯文件存储 —— 按照沪光 MES 规范存储过程/检测文件。
/// 
/// 目录结构:
///   {root}/{厂商代码}/{6位年月}/{工序派工单}/{线码}/{工站代码}/{文件名}.{扩展名}
/// 
/// 文件命名规则: 仅允许 ASCII 字符集 a-zA-Z、0-9、-_.~
/// </summary>
public class TraceFileStorage
{
	private readonly Logger _logger = LogManager.GetLogger("MES");
	private readonly string _root;

	/// <summary>合法的文件名字符：英文大小写、数字、-_.~</summary>
	private static readonly Regex ValidFileNameRegex = new(
		@"^[a-zA-Z0-9\-_\.~]+$", RegexOptions.Compiled);

	public TraceFileStorage(AppConfig config)
	{
		_root = config.TraceFileStorageRoot;
	}

	/// <summary>
	/// 构建存储目录路径。
	/// 参数均为文档规定字段，不能包含路径分隔符。
	/// </summary>
	public string BuildDirectory(
		string vendorCode,
		string yearMonth,    // 6位，如 "202207"
		string dispatchNo,   // 工序派工单号
		string lineCode,     // 线码
		string stationCode)  // 工站代码
	{
		// Unix 风格分隔符
		return $"{_root}/{vendorCode}/{yearMonth}/{dispatchNo}/{lineCode}/{stationCode}";
	}

	/// <summary>
	/// 验证文件名是否合法（仅 ASCII 字母数字和 -_.~）
	/// </summary>
	public bool IsValidFileName(string fileName)
	{
		return ValidFileNameRegex.IsMatch(fileName);
	}

	/// <summary>
	/// 将文件复制到追溯存储目录。
	/// </summary>
	/// <returns>存储后的完整路径（Unix 分隔符），失败返回 null</returns>
	public async Task<string?> StoreAsync(
		string sourceFilePath,
		string vendorCode,
		string yearMonth,
		string dispatchNo,
		string lineCode,
		string stationCode,
		string? targetFileName = null)
	{
		try
		{
			var fileName = targetFileName ?? Path.GetFileName(sourceFilePath);

			// 文件名校验
			if (!IsValidFileName(fileName))
			{
				_logger.Warn("[TraceFile] 文件名不合法（仅允许 a-zA-Z0-9 -_.~）: {0}", fileName);
				return null;
			}

			// 构建目标目录并创建
			var dir = BuildDirectory(vendorCode, yearMonth, dispatchNo, lineCode, stationCode);
			Directory.CreateDirectory(dir);

			// 拼接目标路径
			var destPath = Path.Combine(dir, fileName);

			// 异步复制
			await using var sourceStream = new FileStream(sourceFilePath, FileMode.Open, FileAccess.Read);
			await using var destStream = new FileStream(destPath, FileMode.Create, FileAccess.Write);
			await sourceStream.CopyToAsync(destStream).ConfigureAwait(false);

			// 返回 Unix 分隔符路径（用于上报 MES）
			var unixPath = $"{dir}/{fileName}";
			_logger.Info("[TraceFile] 存储成功: {0}", unixPath);
			return unixPath;
		}
		catch (Exception ex)
		{
			_logger.Error(ex, "[TraceFile] 存储失败: {0} -> {1}/{2}/{3}/{4}/{5}",
				sourceFilePath, vendorCode, yearMonth, dispatchNo, lineCode, stationCode);
			return null;
		}
	}

	/// <summary>
	/// 批量存储，返回成功存储的路径列表。
	/// </summary>
	public async Task<List<string>> StoreBatchAsync(
		IEnumerable<string> sourceFiles,
		string vendorCode,
		string yearMonth,
		string dispatchNo,
		string lineCode,
		string stationCode)
	{
		var results = new List<string>();
		foreach (var file in sourceFiles)
		{
			var stored = await StoreAsync(file, vendorCode, yearMonth, dispatchNo, lineCode, stationCode).ConfigureAwait(false);
			if (stored != null) results.Add(stored);
		}
		return results;
	}
}
