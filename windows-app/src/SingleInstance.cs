using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace YoutubeMask
{
    /// <summary>
    /// 앱이 두 번 이상 실행되지 않게 합니다.
    /// 이미 떠 있으면 그 창을 앞으로 가져오고, 열려던 주소를 넘겨줍니다.
    /// (크롬에서 유튜브에 들어갈 때마다 창이 새로 뜨는 것을 막습니다.)
    /// </summary>
    internal static class SingleInstance
    {
        private const string MutexName = @"Local\YoutubeMask.SingleInstance";
        private const string PropName = "YoutubeMaskMainWindow";

        public const int WM_COPYDATA = 0x004A;
        public static readonly IntPtr MessageId = new IntPtr(0x59534D31);   // 'YSM1'

        private static Mutex mutex;   // 프로세스가 살아있는 동안 유지되어야 합니다.

        [StructLayout(LayoutKind.Sequential)]
        public struct CopyDataStruct
        {
            public IntPtr dwData;
            public int cbData;
            public IntPtr lpData;
        }

        private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr param);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc cb, IntPtr param);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetPropW(IntPtr hwnd, string name);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool SetPropW(IntPtr hwnd, string name, IntPtr value);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern bool AllowSetForegroundWindow(int processId);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hwnd, int cmd);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hwnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessageTimeoutW(
            IntPtr hwnd, int msg, IntPtr wParam, ref CopyDataStruct lParam,
            int flags, int timeoutMs, out IntPtr result);

        private const int SW_RESTORE = 9;
        private const int ASFW_ANY = -1;
        private const int SMTO_ABORTIFHUNG = 0x0002;

        /// <summary>첫 번째 실행이면 true. false 면 이미 앱이 떠 있는 것입니다.</summary>
        public static bool TryAcquire()
        {
            bool created;
            mutex = new Mutex(true, MutexName, out created);
            return created;
        }

        /// <summary>이 창이 '유튜브 도파민 지킴이'의 본 창임을 표시합니다.</summary>
        public static void Mark(IntPtr hwnd)
        {
            SetPropW(hwnd, PropName, new IntPtr(1));
        }

        /// <summary>이미 떠 있는 창을 찾아 앞으로 가져오고 주소를 넘깁니다.</summary>
        public static bool SendToExisting(string url)
        {
            IntPtr target = IntPtr.Zero;

            EnumWindows(delegate (IntPtr hwnd, IntPtr param)
            {
                if (GetPropW(hwnd, PropName) == IntPtr.Zero) return true;   // 계속 찾기
                target = hwnd;
                return false;                                               // 찾았으니 중단
            }, IntPtr.Zero);

            if (target == IntPtr.Zero) return false;

            AllowSetForegroundWindow(ASFW_ANY);
            if (IsIconic(target)) ShowWindow(target, SW_RESTORE);
            SetForegroundWindow(target);

            bool delivered = false;
            string payload = url == null ? "" : url;
            byte[] bytes = Encoding.Unicode.GetBytes(payload + "\0");
            IntPtr buffer = Marshal.AllocHGlobal(bytes.Length);
            try
            {
                Marshal.Copy(bytes, 0, buffer, bytes.Length);

                CopyDataStruct data = new CopyDataStruct();
                data.dwData = MessageId;
                data.cbData = bytes.Length;
                data.lpData = buffer;

                // 앱이 잠깐 바쁘더라도 크롬이 멈추지 않도록 시간 제한을 둡니다.
                IntPtr result;
                IntPtr ok = SendMessageTimeoutW(target, WM_COPYDATA, IntPtr.Zero, ref data,
                    SMTO_ABORTIFHUNG, 5000, out result);

                // 전달에 실패하면(사라지는 중인 창 등) false 를 돌려주어
                // 호출한 쪽이 앱을 정상적으로 새로 띄우게 합니다.
                delivered = ok != IntPtr.Zero;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
            return delivered;
        }
    }
}
