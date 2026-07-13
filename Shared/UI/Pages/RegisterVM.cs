using System.Linq;
using AppZC.Models.DB;
using AppZC.Services;
using NLog;
using ZC.Mvvm;
using ZC.UI.Models;
using User = AppZC.Models.DB.User;

namespace AppZC.UI.Pages;

[AddToIOC(Lifetime = LifetimeType.Singleton)]
[ObservableObject(IncludeAllPartialProperty = true)]
public partial class RegisterVM : ZC.Mvvm.ObservableObject
{
	private readonly Logger _logger = LogManager.GetLogger("Register");

	private readonly DatabaseService _db;

	private Logger SqlLogger => LogManager.GetLogger("SQL");

	public partial string? Account { get; set; }
	public partial string? Password { get; set; }
	public partial string? ConfirmPassword { get; set; }
	public partial string? Name { get; set; }
	public partial string? Phone { get; set; }

	public RegisterVM(DatabaseService databaseService)
	{
		_db = databaseService;
	}

	public void @Register()
	{
		if (string.IsNullOrWhiteSpace(Account))
		{
			ZC.UI.Notification.Show(new UiNotification("注册", "请输入账号", UiMessageType.Warning));
			_logger.Info("注册操作：账号为空");
			return;
		}

		if (string.IsNullOrWhiteSpace(Password))
		{
			ZC.UI.Notification.Show(new UiNotification("注册", "请输入密码", UiMessageType.Warning));
			_logger.Info("注册操作：密码为空");
			return;
		}

		if (Password != ConfirmPassword)
		{
			ZC.UI.Notification.Show(new UiNotification("注册", "两次输入的密码不一致", UiMessageType.Warning));
			_logger.Info("注册操作：密码不一致");
			return;
		}

		try
		{
			var startTime = DateTime.Now;
			SqlLogger.Info($"开始检查账号是否已存在，账号: {Account}");

			var exists = _db.Client.Queryable<User>()
				.Where(u => u.Account == Account)
				.Any();

			if (exists)
			{
				SqlLogger.Warn($"注册失败，账号已存在: {Account}");
				ZC.UI.Notification.Show(new UiNotification("注册失败", "该账号已被注册，请使用其他账号", UiMessageType.Error));
				_logger.Warn($"注册失败，账号已存在: {Account}");
				LogManager.Flush();
				return;
			}

			SqlLogger.Info($"账号可用，开始创建新用户，账号: {Account}");

			var newUser = new User
			{
				Account = Account,
				Name = Name,
				Phone = Phone
			};
			newUser.SetPassword(Password ?? "");

			var userId = _db.Client.Insertable(newUser).ExecuteReturnIdentity();
			var elapsed = (DateTime.Now - startTime).TotalMilliseconds;

			SqlLogger.Info($"用户注册成功，用户ID: {userId}, 账号: {Account}, 耗时: {elapsed:F2}ms");
			ZC.UI.Notification.Show(new UiNotification("注册成功", $"账号 {Account} 注册成功", UiMessageType.Success));
			_logger.Info($"用户注册成功，账号: {Account}, 用户ID: {userId}");

			Account = string.Empty;
			Password = string.Empty;
			ConfirmPassword = string.Empty;
			Name = string.Empty;
			Phone = string.Empty;

			LogManager.Flush();

			BackToLogin();
		}
		catch (Exception ex)
		{
			SqlLogger.Error(ex, $"用户注册异常，账号: {Account}，错误: {ex.Message}");
			ZC.UI.Notification.Show(new UiNotification("注册错误", $"注册失败: {ex.Message}", UiMessageType.Error));
			_logger.Error(ex, $"注册时发生错误，账号: {Account}, 错误: {ex.Message}");
			LogManager.Flush();
		}
	}

	public void @BackToLogin()
	{
		(App.CurrentApp.MainWindow?.DataContext as AppVM)?.NavigateTo("主页");
	}
}
