using System.Windows;
using System.Windows.Threading;
using AppZC.Services;
using ZC.Mvvm;

namespace AppZC.UI.Pages;

[AddToIOC(Lifetime = LifetimeType.Singleton)]
[ObservableObject(IncludeAllPartialProperty = true)]
public partial class ParamConfigVM : ZC.Mvvm.ObservableObject
{
	public partial bool IsUnlocked { get; set; }

	public partial float Material1LeftSetEdit { get; set; }
	public partial float Material1RightSetEdit { get; set; }
	public partial float Material2LeftSetEdit { get; set; }
	public partial float Material2RightSetEdit { get; set; }
	/// <summary>MES 屏蔽开关（1=屏蔽 / 0=关闭）</summary>
	public partial bool MesShield { get; set; }

	/// <summary>是否 PLC 已连接</summary>
	public partial bool PlcConnected { get; set; }
	public partial int OkTotal { get; set; }
	public partial int NgTotal { get; set; }

	// 解锁时的原始值（取消时恢复）
	private float _material1LeftSetOrig;
	private float _material1RightSetOrig;
	private float _material2LeftSetOrig;
	private float _material2RightSetOrig;
	private bool _mesShieldOrig;

	private DispatcherTimer? _autoLockTimer;
	private readonly DispatcherTimer _pollTimer;

	public ParamConfigVM()
	{
		// 定时刷新 PLC 连接状态和当前值（仅显示用，不解锁也能看到）
		_pollTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
		_pollTimer.Tick += (_, _) => RefreshPlcValues();
		_pollTimer.Start();

		RefreshPlcValues();
	}

	private void RefreshPlcValues()
	{
		var plc = App.CurrentApp?.Plc;
		var snapshot = plc?.Snapshot;
		PlcConnected = snapshot?.IsConnected == true;

		if (snapshot == null) return;
		OkTotal = snapshot.OkTotal;
		NgTotal = snapshot.NgTotal;

		if (!PlcConnected || IsUnlocked) return;

		Material1LeftSetEdit = snapshot.Material1LeftSet;
		Material1RightSetEdit = snapshot.Material1RightSet;
		Material2LeftSetEdit = snapshot.Material2LeftSet;
		Material2RightSetEdit = snapshot.Material2RightSet;
		MesShield = snapshot.MesShield;
	}

	/// <summary>弹出密码框验证，通过后解锁</summary>
	public void @Unlock()
	{
		var dialog = new UnlockDialog();
		dialog.Owner = Application.Current.MainWindow;
		var result = dialog.ShowDialog();
		if (result != true || string.IsNullOrEmpty(dialog.Password))
			return;

		if (dialog.Password != "88888")
		{
			MessageBox.Show("密码错误", "验证失败",
				MessageBoxButton.OK, MessageBoxImage.Warning);
			return;
		}

		// 保存当前值为原始值（取消时恢复）
		_material1LeftSetOrig = Material1LeftSetEdit;
		_material1RightSetOrig = Material1RightSetEdit;
		_material2LeftSetOrig = Material2LeftSetEdit;
		_material2RightSetOrig = Material2RightSetEdit;
		_mesShieldOrig = MesShield;

		IsUnlocked = true;

		// 启动 3 分钟自动锁定
		_autoLockTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(3) };
		_autoLockTimer.Tick += (_, _) => @Lock();
		_autoLockTimer.Start();
	}

	/// <summary>确认写入：左拉力、右拉力、MES 屏蔽写入 PLC</summary>
	public void @Confirm()
	{
		if (!IsUnlocked) return;

		if (!PlcConnected)
		{
			MessageBox.Show("PLC 未连接，参数未写入", "写入失败",
				MessageBoxButton.OK, MessageBoxImage.Warning);
			return;
		}

		var plc = App.CurrentApp?.Plc;
		var material1 = PlcService.GetTensionAddresses(1);
		var material2 = PlcService.GetTensionAddresses(2);
		plc?.WriteFloat(material1.LeftSet, Material1LeftSetEdit);
		plc?.WriteFloat(material1.RightSet, Material1RightSetEdit);
		plc?.WriteFloat(material2.LeftSet, Material2LeftSetEdit);
		plc?.WriteFloat(material2.RightSet, Material2RightSetEdit);
		plc?.WriteD902(MesShield ? (short)1 : (short)0);

		// 写入后保持当前编辑权限，并以已写入值作为后续取消操作的恢复基准。
		_material1LeftSetOrig = Material1LeftSetEdit;
		_material1RightSetOrig = Material1RightSetEdit;
		_material2LeftSetOrig = Material2LeftSetEdit;
		_material2RightSetOrig = Material2RightSetEdit;
		_mesShieldOrig = MesShield;

		MessageBox.Show("参数写入完成", "写入成功",
			MessageBoxButton.OK, MessageBoxImage.Information);
	}

	/// <summary>取消：恢复原始值并锁定</summary>
	public void @Cancel()
	{
		if (!IsUnlocked) return;

		Material1LeftSetEdit = _material1LeftSetOrig;
		Material1RightSetEdit = _material1RightSetOrig;
		Material2LeftSetEdit = _material2LeftSetOrig;
		Material2RightSetEdit = _material2RightSetOrig;
		MesShield = _mesShieldOrig;

		@Lock();
	}

	/// <summary>锁定，恢复只读状态</summary>
	private void @Lock()
	{
		if (!IsUnlocked) return;
		IsUnlocked = false;
		_autoLockTimer?.Stop();
		_autoLockTimer = null;
	}
}
