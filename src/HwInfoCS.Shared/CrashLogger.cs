using System.Text;

namespace HwInfoCS.Shared;

/// <summary>全局崩溃日志：捕获未处理异常并写日志文件，避免静默退出。</summary>
public static class CrashLogger
{
    private static readonly string LogPath = Path.Combine(
        AppContext.BaseDirectory, "HwInfo_error.log");

    /// <summary>在程序入口最早期调用，注册 AppDomain / Task 未处理异常钩子。</summary>
    public static void Install(string appName)
    {
        AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            Log(appName, "AppDomain.UnhandledException", e.ExceptionObject as Exception);
        System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (s, e) =>
        {
            Log(appName, "TaskScheduler.UnobservedTaskException", e.Exception);
            e.SetObserved();
        };
        // 启动标记：若日志只有 Started 无 Exception，说明崩溃发生在托管代码之前
        // （原生宿主/OS 版本/被安全软件拦截），需用 cmd 运行查看原生错误。
        try
        {
            File.AppendAllText(LogPath,
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] ==== {appName} 启动 (托管代码已运行) ===={Environment.NewLine}",
                Encoding.UTF8);
        }
        catch { }
    }

    /// <summary>记录一条异常日志。供各 App 的 DispatcherUnhandledException 调用。</summary>
    public static void Log(string appName, string source, Exception? ex)
    {
        try
        {
            var sb = new StringBuilder();
            sb.AppendLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{source}] {appName} 未处理异常:");
            sb.AppendLine(ex?.ToString() ?? "(null)");
            sb.AppendLine(new string('-', 60));
            File.AppendAllText(LogPath, sb.ToString(), Encoding.UTF8);
        }
        catch { }
    }
}
