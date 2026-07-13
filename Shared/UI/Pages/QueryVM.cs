using System.Collections.ObjectModel;
using System.Windows;
using AppZC.Models.DB;
using AppZC.Services;
using ZC.Mvvm;

namespace AppZC.UI.Pages;

[AddToIOC(Lifetime = LifetimeType.Singleton)]
[ObservableObject(IncludeAllPartialProperty = true)]
public partial class QueryVM : ZC.Mvvm.ObservableObject
{
	private readonly DatabaseService _db;

	// ── 派工单 ──
	public ObservableCollection<DispatchOrder> DispatchOrders { get; } = [];
	public partial DispatchOrder? SelectedDispatch { get; set; }

	// ── 生产结果 ──
	public ObservableCollection<ProductionResult> ProductionResults { get; } = [];

	// ── 筛选 ──
	public partial string FilterDispatchNo { get; set; } = string.Empty;
	public partial string FilterSN { get; set; } = string.Empty;
	public partial DateTime FilterDateStart { get; set; } = DateTime.Today;
	public partial DateTime FilterDateEnd { get; set; } = DateTime.Today.AddDays(1);

	// ── 汇总 ──
	public partial int TotalCount { get; set; }
	public partial int OkCount { get; set; }
	public partial int NgCount { get; set; }

	public QueryVM(DatabaseService db)
	{
		_db = db;
		LoadDispatchOrders();
	}

	/// <summary>加载派工单列表（最近30天）</summary>
	public void @LoadDispatchOrders()
	{
		try
		{
			var cutoff = DateTime.Now.AddDays(-30);
			var list = _db.Client.Queryable<DispatchOrder>()
				.Where(d => d.ReceivedAt >= cutoff)
				.OrderByDescending(d => d.ReceivedAt)
				.ToList();
			DispatchOrders.Clear();
			foreach (var item in list) DispatchOrders.Add(item);
		}
		catch (Exception ex)
		{
			MessageBox.Show($"加载派工单失败: {ex.Message}");
		}
	}

	/// <summary>按筛选条件查询生产结果</summary>
	public void @QueryResults()
	{
		try
		{
			var q = _db.Client.Queryable<ProductionResult>();

			if (!string.IsNullOrWhiteSpace(FilterDispatchNo))
				q = q.Where(r => r.DispatchNo.Contains(FilterDispatchNo));
			if (!string.IsNullOrWhiteSpace(FilterSN))
				q = q.Where(r => r.SN.Contains(FilterSN));

			q = q.Where(r => r.CreatedAt >= FilterDateStart && r.CreatedAt < FilterDateEnd);
			q = q.OrderByDescending(r => r.CreatedAt);

			var list = q.ToList();
			ProductionResults.Clear();
			foreach (var item in list) ProductionResults.Add(item);

			TotalCount = list.Count;
			OkCount = list.Count(r => r.CheckResult == "OK");
			NgCount = list.Count(r => r.CheckResult == "NG");
		}
		catch (Exception ex)
		{
			MessageBox.Show($"查询失败: {ex.Message}");
		}
	}

	/// <summary>选中派工单后加载对应生产结果</summary>
	partial void OnSelectedDispatchChanged(DispatchOrder? value)
	{
		if (value == null) return;
		FilterDispatchNo = value.DispatchNo;
		QueryResults();
	}
}
