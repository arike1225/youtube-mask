using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace YoutubeMask
{
    /// <summary>
    /// exe 하나만 배포하기 위해, WebView2 관련 DLL 과 css/js 자원을 exe 안에 넣어두고
    /// 실행할 때 꺼내 쓰는 도우미입니다.
    ///  - 관리(.NET) DLL : 메모리에서 바로 로드
    ///  - 네이티브 DLL   : %LOCALAPPDATA%\YoutubeMask\native 에 풀어놓고 로드
    /// </summary>
    internal static class Embedded
    {
        private static readonly Dictionary<string, Assembly> Cache = new Dictionary<string, Assembly>();

        // exe 안에 심어둔 관리 DLL 이름 → 자원 이름
        private static readonly Dictionary<string, string> Managed = new Dictionary<string, string>
        {
            { "Microsoft.Web.WebView2.Core", "YoutubeMask.Microsoft.Web.WebView2.Core.dll" },
            { "Microsoft.Web.WebView2.WinForms", "YoutubeMask.Microsoft.Web.WebView2.WinForms.dll" }
        };

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetDllDirectoryW(string path);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryW(string path);

        public static Assembly Resolve(object sender, ResolveEventArgs args)
        {
            string simpleName = new AssemblyName(args.Name).Name;

            lock (Cache)
            {
                Assembly cached;
                if (Cache.TryGetValue(simpleName, out cached)) return cached;

                string resource;
                if (!Managed.TryGetValue(simpleName, out resource)) return null;

                byte[] bytes = ReadResource(resource);
                if (bytes == null) return null;

                Assembly asm = Assembly.Load(bytes);
                Cache[simpleName] = asm;
                return asm;
            }
        }

        /// <summary>WebView2Loader.dll(네이티브)을 풀어놓고 미리 로드합니다.</summary>
        public static void PrepareNative()
        {
            byte[] bytes = ReadResource("YoutubeMask.WebView2Loader.dll");
            if (bytes == null) return;

            // 길이를 폴더 이름에 넣어, 나중에 SDK 를 올려도 새 파일이 쓰이도록 합니다.
            string dir = Path.Combine(Settings.DataDir, "native", bytes.Length.ToString());
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "WebView2Loader.dll");

            try
            {
                if (!File.Exists(path) || new FileInfo(path).Length != bytes.Length)
                {
                    File.WriteAllBytes(path, bytes);
                }
            }
            catch (IOException)
            {
                // 다른 인스턴스가 이미 쓰고 있는 경우 — 그대로 사용합니다.
            }
            catch (UnauthorizedAccessException)
            {
            }

            SetDllDirectoryW(dir);
            LoadLibraryW(path);
        }

        public static byte[] ReadResource(string name)
        {
            Assembly self = Assembly.GetExecutingAssembly();
            using (Stream s = self.GetManifestResourceStream(name))
            {
                if (s == null) return null;
                using (MemoryStream ms = new MemoryStream())
                {
                    s.CopyTo(ms);
                    return ms.ToArray();
                }
            }
        }

        public static string ReadTextResource(string name)
        {
            byte[] bytes = ReadResource(name);
            if (bytes == null) return "";
            // BOM 이 있으면 제거하고 UTF-8 로 읽습니다.
            using (MemoryStream ms = new MemoryStream(bytes))
            using (StreamReader r = new StreamReader(ms, new UTF8Encoding(false), true))
            {
                return r.ReadToEnd();
            }
        }
    }
}
