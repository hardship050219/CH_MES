using BarTender;
using NLog;
using System.Diagnostics;
using System.Drawing.Printing;
using System.Runtime.InteropServices;

namespace AppZC.Services
{
    /// <summary>
    /// 使用BarTender软件控制打标机/打印机
    /// </summary>
    public class PrinterApp : IDisposable
    {
        private static readonly Logger Logger = LogManager.GetLogger("Printer");

        /// <summary>
        /// The BarTender 打印引擎
        /// </summary>
        BarTender.Application btapp = null!;
        /// <summary>
        /// 由本实例启动的 BarTender 进程（bartend.exe）ID 集合，
        /// 用于在 Dispose 时彻底关闭，避免残留后台进程。
        /// </summary>
        private readonly List<int> _spawnedBartenderPids = new();
        /// <summary>
        /// 是否已经释放
        /// </summary>
        private bool _disposed = false;
        /// <summary>
        /// 模板控制类
        /// </summary>
        public Format? Format { get; private set; }
        // public static Printer Instance = new Printer();
        /// <summary>
        /// 打标模板文件的路径
        /// </summary>
        public string Path;
        /// <summary>
        /// 模板预览图
        /// </summary>
        public Image PrintImage;
        //public Dictionary<string, string> ParamsDic;//变量
        /// <summary>
        /// 变量
        /// </summary>
        public List<(string, string)> ParamsList;
        /// <summary>
        /// 当前打印机状态
        /// </summary>
        public PrintStateEnum CurrentState = PrintStateEnum.未初始化;
        /// <summary>
        /// 当前使用的打印机
        /// </summary>
        public string PrinterName;
        
        /// <summary>
        /// </summary>
        /// <param name="path"></param>
        /// <param name="printerName"></param>
        public PrinterApp()
        {
            // 启动 BarTender COM 之前，记录已存在的 bartend.exe 进程，
            // 用于在 Dispose 时识别并关闭由本实例新启动的进程。
            HashSet<int> existingPids;
            try
            {
                existingPids = Process.GetProcessesByName("bartend").Select(p => p.Id).ToHashSet();
            }
            catch
            {
                existingPids = new HashSet<int>();
            }

            btapp ??= new BarTender.Application();

            // bartend.exe 进程的启动可能略滞后于 COM 构造返回，多次扫描以确保抓到。
            try
            {
                for (int attempt = 0; attempt < 10; attempt++)
                {
                    foreach (var p in Process.GetProcessesByName("bartend"))
                    {
                        if (!existingPids.Contains(p.Id) && !_spawnedBartenderPids.Contains(p.Id))
                        {
                            _spawnedBartenderPids.Add(p.Id);
                        }
                    }
                    if (_spawnedBartenderPids.Count > 0) break;
                    Thread.Sleep(200);
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "记录 BarTender 进程失败");
            }

            Logger.Info($"BarTender 已启动，跟踪进程 PID=[{string.Join(",", _spawnedBartenderPids)}]");
        }
        
        /// <summary>
        /// 打开打印机
        /// </summary>
        /// <param name="path"></param>
        /// <returns></returns>
        public PrintStateEnum OpenFormat()
        {
            try
            {
                CurrentState = PrintStateEnum.未初始化;
                ParamsList = new List<(string, string)>();
                Format?.Close();
                Format = btapp.Formats.Open(Path,true,"");
                if (Format != null)
                {
                    CurrentState = PrintStateEnum.就绪;
                    Logger.Info("打印机初始化完成");
                }
            }
            catch (Exception ex)
            {
                Format = null;
                CurrentState = PrintStateEnum.未初始化;
                Logger.Error(ex, "初始化打印机失败");
                if (ex.InnerException != null)
                    Logger.Error(ex.InnerException, "打印机初始化内部错误");
            }
            return CurrentState;
        }

        // 获取打印机状态的方法
        /*static PrinterStatus GetPrinterStatus(string printerName)
        {
            PrinterSettings printerSettings = new PrinterSettings();
            printerSettings.PrinterName = printerName;

            // 判断打印机是否准备就绪
            if (printerSettings.IsValid)
            {
                return PrinterStatus.Ready;
            }
            else
            {
                return PrinterStatus.NotReady;
            }
        }*/

        // 打印机状态枚举
        public enum PrinterStatus
        {
            Ready,
            NotReady
        }
        /// <summary>
        /// 修改模板参数
        /// </summary>
        /// <param name="key"></param>
        /// <param name="value"></param>
        public void ChangeParams(string key, string value)
        {
            if (Format == null)
            {
                return;
            }
            Format.SetNamedSubStringValue(key, value);
            //RefreshParams();
        }
        /// <summary>
        /// 根据索引改变参数
        /// </summary>
        /// <param name="index"></param>
        /// <param name="value"></param>
        public void ChangeParams(int index, string value)
        {
            var key = ParamsList[index].Item1;
            ChangeParams(key, value);
        }
        /// <summary>
        /// 改变打印机
        /// </summary>
        /// <param name="name"></param>
        /// <returns></returns>
       /* public PrintStateEnum ChangePrinter(string name)
        {
            if (!IsExistPrinter(name))
            {
                CurrentState = PrintStateEnum.查找打印机失败;
                return CurrentState;
            }
            CurrentState = PrintStateEnum.就绪;
            Format.PrintSetup.Printer = name;
            return CurrentState;
        }*/
        /// <summary>
        /// 
        /// </summary>
        /// <param name="identicalCopys">完全一样的复制次数</param>
        /// <param name="serializedCopys">序列化复制次数</param>
        public bool Print(out string message, int timeout = 10000, int identicalCopys = 1, int serializedCopys = 1)
        {
            Stopwatch sw1 = Stopwatch.StartNew();
            message = "";
            if (Format == null)
            {
                message = "未加载打印模板,无法打印!";
                return false;
            }
            if (CurrentState != PrintStateEnum.就绪)
            {
                message = "当前状态未就绪,无法打印!";
                return false;
            }
            Format.PrintSetup.IdenticalCopiesOfLabel = 1;
            Format.PrintSetup.NumberSerializedLabels = 1;
            //format.UseDatabase = true;
            sw1.Stop();
            Logger.Info($"打印前置准备耗时 ...[{sw1.Elapsed.TotalSeconds}]");
            //CurrentState = PrintStateEnum.打印中;
            Logger.Info("开始打印 ...");
            Stopwatch sw = Stopwatch.StartNew();
            //format.Print("Test01",false,-1,out  var msg);
            int resultCount = Format.PrintOut(false, false);
           //BtPrintResult result = format.Print("",false,-1,out var msg);
            
            //format.Print()
            sw.Stop();
            
            Logger.Info($"打印完成 [{resultCount}] ...耗时{sw.Elapsed.TotalSeconds}");
            string messageString = "";
            bool res = true;
                /*foreach (Seagull.BarTender.Print.Message m in msg)
                {
                    //假如有错误，则输出错误信息
                    if (m.ID == 1750)
                    {
                        continue;
                    }
                    if (m.ID == 1100)
                    {
                        continue;
                    }
                    //假如有错误，则输出错误信息
                    if (m.Severity == MessageSeverity.Error)
                    {
                        messageString += "\n" + m.Text;
                        res = false;
                    }
                }
            message = messageString;*/
            CurrentState = PrintStateEnum.就绪;
            return true;
        }

        public void Close()
        {
            Format?.Close();
            btapp?.Quit(BarTender.BtSaveOptions.btDoNotSaveChanges);
        }
       /* public bool IsExistPrinter(string printer)
        {
            List<string> printers = new ();
            
            foreach (string printerItem in PrinterSettings.InstalledPrinters)
            {
                printers.Add(printerItem);
            }

            var result = printers.FirstOrDefault(r => r == printer);
            if (result == null)
            {
                Logger.Error($"查找打印机失败!!![{printer}]");
                return false;
            }
            return true;
        }
        public bool IsExistPrinter()
        {
            return IsExistPrinter(PrinterName);
        }*/
       

        /// <summary>
        /// 清空打印任务
        /// </summary>
        /// <param name="printName"></param>
        /// <param name="state"></param>
        /// <returns></returns>
        public static bool ClearPrintAll(string printName)
        {
            /*  PrintServer myPrintServer = new PrintServer();
              PrintQueue pringQueue;
              try
              {
                  pringQueue = myPrintServer.GetPrintQueue(printName);
                  pringQueue.Refresh();
                  PrintJobInfoCollection allPrintJobs = pringQueue.GetPrintJobInfoCollection();
                  foreach (PrintSystemJobInfo printJob in allPrintJobs)
                  {
                      printJob.Cancel();
                  }
              }
              catch (Exception ex) { return false; }*/
            return true;
        }
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            Logger.Info($"PrinterApp.Dispose 开始，跟踪PID=[{string.Join(",", _spawnedBartenderPids)}]");

            // 直接杀进程，不再走 COM Quit / ReleaseComObject / GC.WaitForPendingFinalizers，
            // 避免 STA 线程上调用 COM 释放/终结器导致死锁，进而 Dispose 永远跑不完。
            // 1) 杀掉跟踪到的 PID
            foreach (var pid in _spawnedBartenderPids)
            {
                TryKillBartender(pid);
            }
            _spawnedBartenderPids.Clear();

            // 2) 兜底：杀掉所有在本进程启动之后启动的 bartend.exe
            try
            {
                var selfStart = Process.GetCurrentProcess().StartTime;
                foreach (var p in Process.GetProcessesByName("bartend"))
                {
                    try
                    {
                        if (p.StartTime >= selfStart && !p.HasExited)
                        {
                            TryKillBartender(p.Id);
                        }
                    }
                    catch { /* 访问 StartTime 可能因权限失败，忽略 */ }
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "扫描残留 BarTender 进程失败");
            }

            // 3) best-effort 释放 COM 引用，失败也不影响进程已被杀
            try { Format?.Close(); } catch { }
            Format = null;
            try { btapp?.Quit(BarTender.BtSaveOptions.btDoNotSaveChanges); } catch { }
            try
            {
                if (btapp != null)
                {
                    while (Marshal.ReleaseComObject(btapp) > 0) { }
                }
            }
            catch { }
            btapp = null!;

            Logger.Info("PrinterApp.Dispose 完成");
        }

        /// <summary>
        /// 静态兜底：无视实例状态，杀掉所有在当前进程启动之后启动的 bartend.exe。
        /// 用于在应用退出路径上做最后保险。
        /// </summary>
        public static void KillAllSpawnedBartenders()
        {
            try
            {
                var selfStart = Process.GetCurrentProcess().StartTime;
                int killed = 0;
                foreach (var p in Process.GetProcessesByName("bartend"))
                {
                    try
                    {
                        if (p.StartTime >= selfStart && !p.HasExited)
                        {
                            p.Kill(entireProcessTree: true);
                            p.WaitForExit(1500);
                            killed++;
                        }
                    }
                    catch { /* 忽略单个进程失败 */ }
                }
                Logger.Info($"KillAllSpawnedBartenders 完成，已结束 {killed} 个 bartend.exe");
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "KillAllSpawnedBartenders 失败");
            }
        }

        private static void TryKillBartender(int pid)
        {
            try
            {
                var proc = Process.GetProcessById(pid);
                if (!proc.ProcessName.Equals("bartend", StringComparison.OrdinalIgnoreCase)) return;
                if (proc.HasExited) return;
                proc.Kill(entireProcessTree: true);
                proc.WaitForExit(1500);
                Logger.Info($"已结束 BarTender 进程 PID={pid}");
            }
            catch (ArgumentException) { /* 进程已退出 */ }
            catch (InvalidOperationException) { /* 进程已退出 */ }
            catch (Exception ex)
            {
                Logger.Error(ex, "结束 BarTender 进程 PID={0} 失败", pid);
            }
        }
    }

    public enum PrintStateEnum
    {
        未初始化,
        就绪,
        打印中,
        错误无法打印,
        查找打印机失败,
    }
}