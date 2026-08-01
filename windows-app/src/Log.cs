using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace YoutubeMask
{
    /// <summary>
    /// 문제가 생겼을 때 원인을 알 수 있도록 남기는 기록.
    ///   오류      : 항상 %LOCALAPPDATA%\YoutubeMask\error.log 에 남습니다.
    ///   상세 추적 : 환경변수 YOUTUBE_MASK_TRACE=1 일 때만 남습니다.
    /// </summary>
    internal static class Log
    {
        private static readonly object Gate = new object();

        private static readonly bool Verbose =
            Environment.GetEnvironmentVariable("YOUTUBE_MASK_TRACE") == "1";

        public static void Trace(string message)
        {
            if (!Verbose) return;
            Write("정보", message);
        }

        public static void Error(string where, Exception ex)
        {
            string text = where;
            if (ex != null) text += " → " + ex.GetType().Name + ": " + ex.Message;
            Write("오류", text);

            if (Verbose && ex != null) Write("오류", ex.ToString());
        }

        private static void Write(string kind, string text)
        {
            try
            {
                string path = Path.Combine(Settings.DataDir, "error.log");
                string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture)
                              + "  [" + kind + "] (pid " + System.Diagnostics.Process.GetCurrentProcess().Id + ") "
                              + text + Environment.NewLine;

                lock (Gate)
                {
                    // 파일이 너무 커지지 않게 합니다.
                    if (File.Exists(path) && new FileInfo(path).Length > 256 * 1024)
                    {
                        File.WriteAllText(path, "", new UTF8Encoding(false));
                    }
                    File.AppendAllText(path, line, new UTF8Encoding(false));
                }
            }
            catch (Exception)
            {
                // 기록에 실패해도 앱 동작에는 영향이 없어야 합니다.
            }
        }
    }
}
