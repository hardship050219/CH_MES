using AppZC.Ext.BinStructs;
using ZC.Mvvm;

namespace AppZC.UI.Pages;

[AddToIOC(Lifetime = LifetimeType.Singleton)]
public partial class PlcMonitorVM : ZC.Mvvm.ObservableObject
{
	/// <summary>
	/// 直接引用单例的 PlcStruct，界面直接绑定其属性即可。
	/// </summary>
	public PlcStruct ReadStruct { get; }

	public PlcMonitorVM(PlcStruct plcStruct)
	{
		ReadStruct = plcStruct;
	}
}
