using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace YoutubeMask
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            // 이미 앱이 떠 있으면 새로 띄우지 않고, 그 창에 주소만 넘기고 끝냅니다.
            // (크롬에서 유튜브를 누를 때마다 창이 쌓이는 것을 막습니다.)
            string[] argv = Environment.GetCommandLineArgs();
            string requested = argv.Length > 1 ? argv[1] : null;

            Log.Trace("시작 (인자: " + (requested == null ? "없음" : requested) + ")");

            AppDomain.CurrentDomain.UnhandledException += delegate (object s, UnhandledExceptionEventArgs e)
            {
                Log.Error("처리되지 않은 오류", e.ExceptionObject as Exception);
            };
            Application.ThreadException += delegate (object s, System.Threading.ThreadExceptionEventArgs e)
            {
                Log.Error("화면 처리 중 오류", e.Exception);
            };
            Application.ApplicationExit += delegate { Log.Trace("종료"); };

            if (!SingleInstance.TryAcquire())
            {
                bool sent = SingleInstance.SendToExisting(requested);
                Log.Trace("이미 실행 중 → 기존 창에 전달 " + (sent ? "성공(종료)" : "실패(새로 띄움)"));
                if (sent) return;
            }

            // WebView2 DLL 을 exe 안에서 꺼내 쓰도록 먼저 준비합니다.
            // (이 메서드 안에서는 WebView2 형식을 절대 참조하면 안 됩니다.)
            AppDomain.CurrentDomain.AssemblyResolve += Embedded.Resolve;
            Embedded.PrepareNative();

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            Boot(requested);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Boot(string requested)
        {
            // 관리자 모드에서 앱을 꺼 두었으면, PIN 으로 다시 켜기 전에는 창을 띄우지 않습니다.
            if (!PassAppOffGate()) return;

            string version = RuntimeVersion();
            if (string.IsNullOrEmpty(version))
            {
                DialogResult r = MessageBox.Show(
                    "이 앱을 실행하려면 'Microsoft Edge WebView2 런타임' 이 필요합니다.\r\n\r\n" +
                    "지금 내려받기 페이지를 열까요? (설치 후 앱을 다시 실행하세요)",
                    "유튜브 도파민 지킴이",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);

                if (r == DialogResult.Yes)
                {
                    try { Process.Start("https://go.microsoft.com/fwlink/p/?LinkId=2124703"); }
                    catch (Exception) { }
                }
                return;
            }

            try
            {
                // 실행할 때 유튜브 주소를 함께 주면 그 영상으로 바로 엽니다.
                Application.Run(new MainForm(requested));
            }
            catch (Exception ex)
            {
                MessageBox.Show("앱을 시작하지 못했습니다.\r\n\r\n" + ex.Message,
                    "유튜브 도파민 지킴이", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>
        /// 앱이 꺼진 상태면 관리자 PIN 을 물어보고, 다시 켜야만 계속 진행합니다.
        /// 이것이 App Off 를 되돌리는 유일한 통로입니다.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool PassAppOffGate()
        {
            Settings st = Settings.Load();
            if (!st.AppOff) return true;

            Log.Trace("앱 꺼짐 상태 — 관리자 PIN 확인");

            using (PinGateDialog gate = new PinGateDialog(st))
            {
                if (gate.ShowDialog() != DialogResult.OK) return false;
            }
            using (AdminDialog dlg = new AdminDialog(st))
            {
                if (dlg.ShowDialog() != DialogResult.OK) return false;
            }
            if (st.AppOff) return false;   // 그대로 꺼 두기를 골랐습니다.

            st.Save();
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string RuntimeVersion()
        {
            try
            {
                return Microsoft.Web.WebView2.Core.CoreWebView2Environment.GetAvailableBrowserVersionString();
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
