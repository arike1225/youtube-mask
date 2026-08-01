using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace YoutubeMaskHost
{
    /// <summary>
    /// 크롬(엣지) 네이티브 메시징 호스트.
    ///
    /// 크롬이 이 프로그램을 실행하고 표준입력으로 {"url":"..."} 를 보내면,
    /// 같은 폴더의 '유튜브 도파민 지킴이' 앱을 그 주소로 띄우고 답을 돌려준 뒤 끝납니다.
    ///
    /// 프로토콜: [4바이트 길이(리틀엔디언)][UTF-8 JSON]
    /// 창이 깜빡이지 않도록 winexe 로 빌드하지만, 표준입출력은 그대로 씁니다.
    /// </summary>
    internal static class NativeHost
    {
        // 앞에 있는 이름부터 찾습니다. (가운데는 예전 이름 — 이미 배포된 것 대비)
        private static readonly string[] AppExeNames =
        {
            "유튜브Curtain.exe",
            "유튜브가리개.exe",
            "YoutubeMask.exe"
        };

        private static int Main(string[] args)
        {
            string url = null;

            // ytmask://open?u=... 형태로 직접 실행된 경우도 지원합니다.
            if (args != null && args.Length > 0) url = FromProtocol(args[0]);

            if (url == null) url = ReadMessageUrl();

            // 관리자 모드에서 앱을 꺼 두었으면 아무것도 하지 않습니다.
            // 확장이 이 답을 보고 탭을 닫지 않아, 브라우저에서 그대로 유튜브를 봅니다.
            if (IsAppOff())
            {
                Reply("{\"ok\":false,\"appOff\":true}");
                return 0;
            }

            bool started = Launch(url);

            Reply(started ? "{\"ok\":true}" : "{\"ok\":false,\"error\":\"app not found\"}");
            return started ? 0 : 1;
        }

        // ---------------------------------------------------------- 입력 읽기

        private static string ReadMessageUrl()
        {
            try
            {
                Stream stdin = Console.OpenStandardInput();

                byte[] header = new byte[4];
                if (!ReadExact(stdin, header, 4)) return null;

                int length = BitConverter.ToInt32(header, 0);
                if (length <= 0 || length > 1024 * 1024) return null;

                byte[] body = new byte[length];
                if (!ReadExact(stdin, body, length)) return null;

                return ExtractUrl(Encoding.UTF8.GetString(body));
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static bool ReadExact(Stream s, byte[] buffer, int count)
        {
            int done = 0;
            while (done < count)
            {
                int n = s.Read(buffer, done, count - done);
                if (n <= 0) return false;
                done += n;
            }
            return true;
        }

        /// <summary>{"url":"https://..."} 에서 주소만 꺼냅니다(작은 JSON 이라 직접 읽습니다).</summary>
        private static string ExtractUrl(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;

            int key = json.IndexOf("\"url\"", StringComparison.Ordinal);
            if (key < 0) return null;

            int colon = json.IndexOf(':', key + 5);
            if (colon < 0) return null;

            int start = json.IndexOf('"', colon + 1);
            if (start < 0) return null;

            StringBuilder sb = new StringBuilder();
            for (int i = start + 1; i < json.Length; i++)
            {
                char c = json[i];
                if (c == '\\' && i + 1 < json.Length)
                {
                    char next = json[++i];
                    if (next == 'u' && i + 4 < json.Length)
                    {
                        int code;
                        if (int.TryParse(json.Substring(i + 1, 4),
                                System.Globalization.NumberStyles.HexNumber,
                                System.Globalization.CultureInfo.InvariantCulture, out code))
                        {
                            sb.Append((char)code);
                            i += 4;
                            continue;
                        }
                    }
                    sb.Append(next);   // \/ \" \\ 등
                    continue;
                }
                if (c == '"') break;
                sb.Append(c);
            }

            string url = sb.ToString();
            return url.Length == 0 ? null : url;
        }

        /// <summary>ytmask://open?u=&lt;주소&gt; 형태에서 주소를 꺼냅니다.</summary>
        private static string FromProtocol(string arg)
        {
            if (string.IsNullOrEmpty(arg)) return null;
            if (arg.IndexOf("ytmask:", StringComparison.OrdinalIgnoreCase) != 0) return null;

            int q = arg.IndexOf("u=", StringComparison.Ordinal);
            if (q < 0) return "";                       // 주소 없이 앱만 실행
            string raw = arg.Substring(q + 2).TrimEnd('/');
            try { return Uri.UnescapeDataString(raw); }
            catch (Exception) { return ""; }
        }

        // ------------------------------------------------------- 관리자 모드 확인

        /// <summary>앱의 설정 파일에서 appMode 만 읽습니다(앱과 같은 위치).</summary>
        private static bool IsAppOff()
        {
            try
            {
                string ini = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "YoutubeMask\\settings.ini");
                if (!File.Exists(ini)) return false;

                foreach (string raw in File.ReadAllLines(ini, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    if (line.StartsWith("appMode=", StringComparison.Ordinal))
                    {
                        return line.Substring(8).Trim() == "off";
                    }
                }
            }
            catch (Exception)
            {
                // 설정을 못 읽으면 평소대로(앱 실행) 동작합니다.
            }
            return false;
        }

        // ------------------------------------------------------------ 앱 실행

        private static bool Launch(string url)
        {
            string dir = Path.GetDirectoryName(new Uri(typeof(NativeHost).Assembly.CodeBase).LocalPath);

            string exe = null;
            for (int i = 0; i < AppExeNames.Length; i++)
            {
                string candidate = Path.Combine(dir, AppExeNames[i]);
                if (File.Exists(candidate)) { exe = candidate; break; }
            }
            if (exe == null) return false;

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(exe);
                psi.WorkingDirectory = dir;
                // ⚠️ 반드시 true 여야 합니다.
                //    false 면 앱이 이 호스트의 표준입출력(크롬과 연결된 파이프)을 물려받아,
                //    앱이 꺼질 때까지 크롬 쪽 연결이 닫히지 않습니다.
                psi.UseShellExecute = true;
                if (!string.IsNullOrEmpty(url) && IsYouTube(url)) psi.Arguments = "\"" + url + "\"";
                Process.Start(psi);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>엉뚱한 주소로 앱이 열리지 않도록 확인합니다.</summary>
        private static bool IsYouTube(string url)
        {
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u)) return false;
            if (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps) return false;

            string h = u.Host.ToLowerInvariant();
            return h == "youtube.com" || h.EndsWith(".youtube.com")
                || h == "youtu.be" || h.EndsWith(".youtu.be");
        }

        // -------------------------------------------------------------- 응답

        private static void Reply(string json)
        {
            try
            {
                byte[] payload = Encoding.UTF8.GetBytes(json);
                Stream stdout = Console.OpenStandardOutput();
                stdout.Write(BitConverter.GetBytes(payload.Length), 0, 4);
                stdout.Write(payload, 0, payload.Length);
                stdout.Flush();
            }
            catch (Exception)
            {
                // 표준출력이 없으면(직접 실행 등) 무시합니다.
            }
        }
    }
}
