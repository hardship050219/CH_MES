// ═══════════════════════════════════════════════════════════════
// 此文件由 WPF_CORE 和 MES_Station 共享，位于 Shared/Entry/
// 项目特有逻辑请使用 #if WPF_CORE / #if MES_STATION 区分
// ═══════════════════════════════════════════════════════════════

using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using AppZC.Ext.BinStructs;
using AppZC.Services;
using Newtonsoft.Json;
using NLog;
using SoftwareLicensing;
using ZC.DB;
using ZC.EnhanceApp;
using LogLevel = NLog.LogLevel;

namespace AppZC;

public partial class App : Application
{
	private static readonly Logger StartupLogger = LogManager.GetLogger("ZIT-APP");
	public static App CurrentApp => (App)App.Current;
	public AppConfig Config { get; private set; } = null!;
	public DatabaseService Database { get; private set; } = null!;
	/// <summary>PLC 数据结构单例 —— PlcService 和 PlcMonitorVM 共享此实例</summary>
	public PlcStruct PlcStruct { get; private set; } = null!;
	/// <summary>PLC 通讯服务单例</summary>
	public PlcService Plc { get; private set; } = null!;
	/// <summary>MES 集成服务单例 —— 供 UI / PLC 服务调用</summary>
	public MesIntegrationService MesIntegration { get; private set; } = null!;

	/// <summary>已扫码计数（防重码）</summary>
	private readonly ConcurrentDictionary<string, int> _scanCounts = new();

	/// <summary>
	/// 处理扫码枪输入的 SN：防重码检查 → 询问 MES → 写入 PLC D1000=1。
	/// </summary>
	/// <summary>清空重码计数（清线时调用）</summary>
	public void ResetScanCounts() => _scanCounts.Clear();

	public async Task<(bool Ok, string Message)> HandleScanSnAsync(string sn)
	{
		// ── 防重码检查 ──
		var maxDup = Config.MaxDuplicateSnCount;
		if (maxDup >= 0) // -1 = 不限制
		{
			var count = _scanCounts.GetOrAdd(sn, 0);
			if (count > maxDup)
			{
				var msg = $"条码 {sn} 已重复扫码 {count} 次（允许 {maxDup} 次），已拒绝";
				StartupLogger.Warn(msg);
				return (false, msg);
			}
			_scanCounts[sn] = count + 1;
		}

		var (ok, msg2) = await MesIntegration.CheckSnAsync(sn).ConfigureAwait(false);
		if (ok)
		{
			Plc?.WriteScanOk();
		}
		return (ok, msg2);
	}

	public App() : base()
	{
	}

	protected override void OnExit(ExitEventArgs e)
	{
		Task.Run(Services.ServiceBootstrapper.StopAllAsync).GetAwaiter().GetResult();
		Database?.Dispose();
		LogManager.Flush();
		base.OnExit(e);
	}

	protected override void OnStartup(StartupEventArgs e)
	{
		base.OnStartup(e);

		// ── 0. 控制台 + NLog ──
		EnsureConsoleForLogging();
		InitNLogFallback();
		StartupLogger.Debug("NLog Fallback 模式已启用");

		// ── 全局异常 ──
		AppDomain.CurrentDomain.UnhandledException += (_, args) =>
		{
			Log.Fatal(args.ExceptionObject as Exception, "发生未处理异常!");
			LogManager.Flush();
		};
		TaskScheduler.UnobservedTaskException += (_, args) =>
		{
			Log.Fatal(args.Exception, "未观察到的任务异常!");
			LogManager.Flush();
		};
		DispatcherUnhandledException += (_, args) =>
		{
			Log.Fatal(args.Exception, "UI 线程未处理异常!");
			LogManager.Flush();
			args.Handled = true;
		};

		// ═══════════════════════════════════════════
		StartupLogger.Debug("Initializing ...");
		var startupSw = System.Diagnostics.Stopwatch.StartNew();

		// ── 加载配置 ──
		LogStep("加载配置", () =>
		{
			try { Config = LoadConfig(); }
			catch
			{
				StartupLogger.Warn("配置加载失败，使用默认配置");
				Config = CreateDefaultConfig();
			}
		});

		// ── 日志路径 + NLog 文件 ──
		LogStep("配置日志路径", () =>
		{
			var logPath = ResolveLogPath();

			// 尝试创建目录；若失败则 fallback 到程序目录
			if (!TryCreateLogDirs(logPath))
			{
				var fallback = Path.Combine(AppContext.BaseDirectory, "Logs").Replace('\\', '/');
				StartupLogger.Warn("日志路径 {0} 不可用，回退到 {1}", logPath, fallback);
				logPath = fallback;
				TryCreateLogDirs(logPath); // fallback 目录创建失败则让它抛（程序目录应始终可写）
			}

			Environment.SetEnvironmentVariable("NLOG_LOG_PATH", logPath, EnvironmentVariableTarget.Process);
			ReconfigNLogWithPath(logPath);
			StartupLogger.Info("  日志目录 → {0}", logPath);
		});

		// ── 数据库 ──
		LogStep("初始化数据库", () =>
		{
			Database = new DatabaseService(Config);
			Database.InitializeDatabase();
		});

		// ── PlcStruct ──
		LogStep("创建 PlcStruct", () =>
		{
			PlcStruct = new PlcStruct();
		});

		// ── 软件授权 ──
		LogStep("软件授权", () =>
		{
			const string LicenseProductId = "DiskSortPallet";
			if (!e.Args.Contains("--skip-license", StringComparer.OrdinalIgnoreCase))
			{
				var appLicensePath = Path.Combine(AppContext.BaseDirectory, "license.lic");
				var lic = LicenseGuard.TryValidate(LicenseProductId, appLicensePath);
				if (!lic.IsValid)
				{
					Database?.Dispose();
					LogManager.Flush();
					var full = "软件未授权或授权无效：\n" + lic.Message + "\n\n请将有效的 license.lic 放在程序目录：\n" + appLicensePath;
					if (OperatingSystem.IsWindows())
						App.ShowNativeMessageBox("授权验证失败", full);
					Environment.Exit(2);
				}
			}
		});

		startupSw.Stop();
		StartupLogger.Debug("Initialize Completed ({0}ms)", startupSw.ElapsedMilliseconds);

		// ═══════════════════════════════════════════
		StartupLogger.Debug("Starting ...");
		startupSw.Restart();

		// ── 启动后台服务 ──
		LogStep("启动后台服务", () =>
		{
			Plc = new PlcService(Config, PlcStruct);
			MesIntegration = new MesIntegrationService(Config, Database);

			// ══ PLC 事件 → MES 流程 ══
			// D1000=2/3 时，上报拉力值到 MES
			Plc.OnResultReady += (pressures, isOk, tensionOk) =>
			{
				var sn = MesIntegration.CurrentSN;
				if (string.IsNullOrEmpty(sn))
				{
					StartupLogger.Warn("PLC 检测完成但无当前条码，跳过报工");
					return;
				}
				_ = MesIntegration.ReportWithTensionAsync(sn, pressures, isOk, tensionOkFlags: tensionOk);
			};

			// D1000=0 时，等待扫码
			Plc.OnReadyForScan += () =>
			{
				MesIntegration.CurrentSN = null;
				StartupLogger.Info("PLC 等待扫码，请在扫码枪扫描条码");
			};

			Services.ServiceBootstrapper.Register(Plc);
			Services.ServiceBootstrapper.Register(MesIntegration);
			Services.ServiceBootstrapper.StartAll();
		});

		// ── 启动 UI ──
		var mainWindow = new AppWindow();
		var appVM = new AppVM();
		mainWindow.DataContext = appVM;
		mainWindow.WindowState = WindowState.Maximized;
		mainWindow.Show();

		startupSw.Stop();
		StartupLogger.Debug("Start Completed ({0}ms)", startupSw.ElapsedMilliseconds);

		// ═══════════════════════════════════════════
		PrintBanner();
		LogManager.Flush();
	}

	private static void LogStep(string name, Action action)
	{
		var sw = System.Diagnostics.Stopwatch.StartNew();
		try
		{
			action();
			sw.Stop();
			StartupLogger.Debug("  {0,-12}  完成 ({1}ms)", name, sw.ElapsedMilliseconds);
		}
		catch (Exception ex)
		{
			sw.Stop();
			StartupLogger.Fatal(ex, "  {0,-12}  失败 ({1}ms)", name, sw.ElapsedMilliseconds);
			LogManager.Flush();
			throw;
		}
	}

	private static void PrintBanner()
	{
		var ver = AppVersion.Display;
		var runtime = Path.GetDirectoryName(typeof(object).Assembly.Location) ?? "?";
		var appPath = AppContext.BaseDirectory;

		StartupLogger.Info("  _____  ___   _____       ____    ___   _____   _   _   _____   _____ ");
		StartupLogger.Info(" |__  / |_ _| |_   _|     |  _ \\  / _ \\ |_   _| | \\ | | | ____| |_   _|");
		StartupLogger.Info("   / /   | |    | |       | | | || | | |  | |   |  \\| | |  _|     | |  ");
		StartupLogger.Info("  / /_   | |    | |    _  | |_| || |_| |  | |   | |\\  | | |___    | |  ");
		StartupLogger.Info(" /____| |___|   |_|   (_) |____/  \\___/   |_|   |_| \\_| |_____|   |_|  ");
		StartupLogger.Info("");
		StartupLogger.Info("  Power by ZC.SCADA Team     v{0}", ver);
		StartupLogger.Info("");
		StartupLogger.Info("  Runtime Path       : {0}", runtime);
		StartupLogger.Info("  Application Path   : {0}", appPath);
		StartupLogger.Info("  Application Version: v{0}", ver);
	}

	[DllImport("kernel32.dll")]
	private static extern IntPtr GetConsoleWindow();

	[DllImport("kernel32.dll")]
	private static extern bool AllocConsole();

	private const int StdInputHandle = -10;
	private const int StdOutputHandle = -11;
	private const uint EnableQuickEditMode = 0x0040;
	private const uint EnableExtendedFlags = 0x0080;
	private const uint EnableProcessedOutput = 0x0001;
	private const uint EnableVirtualTerminalProcessing = 0x0004;

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern IntPtr GetStdHandle(int nStdHandle);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool GetConsoleMode(IntPtr hConsoleHandle, out uint lpMode);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool SetConsoleMode(IntPtr hConsoleHandle, uint dwMode);

	private static void EnsureConsoleForLogging()
	{
		if (GetConsoleWindow() == IntPtr.Zero)
			AllocConsole();

		ConfigureConsoleMode();
	}

	/// <summary>
	/// 禁用快速编辑（避免误触选择导致程序卡住），同时保持鼠标滚轮滚动可用。
	/// </summary>
	private static void ConfigureConsoleMode()
	{
		// 输入句柄：关快速编辑，开扩展标志
		var inHandle = GetStdHandle(StdInputHandle);
		if (inHandle != IntPtr.Zero && inHandle != new IntPtr(-1))
		{
			if (GetConsoleMode(inHandle, out var inMode))
			{
				inMode &= ~EnableQuickEditMode;
				inMode |= EnableExtendedFlags;
				SetConsoleMode(inHandle, inMode);
			}
		}

		// 输出句柄：开 VT 处理，保证滚轮滚动正常
		var outHandle = GetStdHandle(StdOutputHandle);
		if (outHandle != IntPtr.Zero && outHandle != new IntPtr(-1))
		{
			if (GetConsoleMode(outHandle, out var outMode))
			{
				outMode |= EnableProcessedOutput | EnableVirtualTerminalProcessing;
				SetConsoleMode(outHandle, outMode);
			}
		}
	}

	/// <summary>解析日志路径：配置值 → 绝对路径（默认 %LOCALAPPDATA%/ZIT/Logs）</summary>
	private string ResolveLogPath()
	{
		var raw = Config.LogPath;
		if (string.IsNullOrWhiteSpace(raw))
		{
			raw = Path.Combine(
				Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
				"ZIT", "Logs");
		}

		return Path.IsPathRooted(raw) ? raw.Replace('\\', '/') : raw.Replace('\\', '/');
	}

	/// <summary>创建日志目录树；失败返回 false（不抛异常）</summary>
	private static bool TryCreateLogDirs(string logPath)
	{
		try
		{
			var subDirs = new[] { logPath,
				Path.Combine(logPath, "MES"), Path.Combine(logPath, "SQL"),
				Path.Combine(logPath, "Operation"), Path.Combine(logPath, "Alarm") };
			foreach (var dir in subDirs)
			{
				if (!Directory.Exists(dir))
					Directory.CreateDirectory(dir);
			}
			return true;
		}
		catch (Exception ex)
		{
			StartupLogger.Warn(ex, "无法创建日志目录 {0}", logPath);
			return false;
		}
	}

	private AppConfig LoadConfig()
	{
		var configPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Configs", "AppConfig.json5");
		if (File.Exists(configPath))
		{
			try
			{
				var json = File.ReadAllText(configPath);
				return JsonConvert.DeserializeObject<AppConfig>(json) ?? CreateDefaultConfig();
			}
			catch (Exception ex)
			{
				StartupLogger.Warn(ex, "json5 解析失败，使用默认配置");
			}
		}
		return CreateDefaultConfig();
	}

	private static AppConfig CreateDefaultConfig() => new()
	{
		GarnetServer = new Newtonsoft.Json.Linq.JObject { { "Port", 1234 }, { "Address", "127.0.0.1" } },
		Database = new() { DbType = DatabaseType.Sqlite, ConnectionString = "Data Source=AppData/AppData.db" },
		TaskServiceHostOptions = new() { MaxRemainStartCount = 1 },
		LogPath = null! // null → ResolveLogPath 走 %LOCALAPPDATA%
	};

	/// <summary>NLog Phase 1：仅控制台输出，确保启动日志不丢失。</summary>
	private static void InitNLogFallback()
	{
		var nlogConfigPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Configs", "NLog.config");
		if (File.Exists(nlogConfigPath))
		{
			try
			{
				LogManager.Configuration = new NLog.Config.XmlLoggingConfiguration(nlogConfigPath);
				return;
			}
			catch
			{
				// 文件损坏，走 fallback
			}
		}

		// 纯控制台 fallback
		var config = new NLog.Config.LoggingConfiguration();
		var consoleTarget = new NLog.Targets.ConsoleTarget("console");
		config.AddRule(LogLevel.Debug, LogLevel.Fatal, consoleTarget);
		LogManager.Configuration = config;
	}

	/// <summary>NLog Phase 2：注入日志路径变量并重载，激活文件日志。</summary>
	private static void ReconfigNLogWithPath(string logPath)
	{
		if (LogManager.Configuration != null)
		{
			LogManager.Configuration.Variables["logpath"] = logPath;
			LogManager.ReconfigExistingLoggers();
		}
	}
	
	private const uint MbIconError = 0x00000010;

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

	/// <summary>启动阶段授权失败等原生提示（顶层 Main 可调用）</summary>
	public static void ShowNativeMessageBox(string caption, string text)
	{
		if (OperatingSystem.IsWindows())
			MessageBoxW(IntPtr.Zero, text, caption, MbIconError);
	}
}
