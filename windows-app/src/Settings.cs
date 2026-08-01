using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace YoutubeMask
{
    /// <summary>
    /// 확장프로그램의 chrome.storage.sync 를 대신하는 로컬 설정 저장소.
    /// %LOCALAPPDATA%\YoutubeMask\settings.ini 에 key=value 형태로 저장합니다.
    /// PIN 은 평문이 아니라 SHA-256 해시로만 보관합니다.
    /// </summary>
    public class Settings
    {
        public bool HideSidebar = true;
        public bool ExpandPlayer = true;
        public bool HideEndscreen = true;
        public bool HidePause = true;
        public bool BlockShortsScroll = true;
        public bool Locked = false;
        public string PinHash = "";

        // ---- 관리자 모드 ----
        public const string ModeOn = "on";              // 앱 켜짐 — 모든 기능 동작
        public const string ModeTimerOff = "timerOff";  // 타이머만 끔 — Curtain·쇼츠 차단은 그대로
        public const string ModeOff = "off";            // 앱 끔 — 앱을 닫고 브라우저에서 유튜브 허용

        public string AppMode = ModeOn;

        /// <summary>시청 시간 제한을 적용할지.</summary>
        public bool TimerEnabled { get { return AppMode == ModeOn; } }

        /// <summary>앱을 꺼 둔 상태인지.</summary>
        public bool AppOff { get { return AppMode == ModeOff; } }

        // ---- 하루 시청 시간(타이머) ----
        public string TimerDay = "";                 // yyyy-MM-dd
        public int GrantedMinutes = 10;              // 오늘 부여한 총 시간(분)
        public int RemainingSeconds = 10 * 60;       // 남은 시간(초)

        public static string DataDir
        {
            get
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "YoutubeMask");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        private static string FilePath
        {
            get { return Path.Combine(DataDir, "settings.ini"); }
        }

        public static Settings Load()
        {
            Settings s = new Settings();
            try
            {
                if (!File.Exists(FilePath)) return s;
                foreach (string raw in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim();
                    string val = line.Substring(eq + 1).Trim();
                    switch (key)
                    {
                        case "hideSidebar": s.HideSidebar = val == "1"; break;
                        case "expandPlayer": s.ExpandPlayer = val == "1"; break;
                        case "hideEndscreen": s.HideEndscreen = val == "1"; break;
                        case "hidePause": s.HidePause = val == "1"; break;
                        case "blockShortsScroll": s.BlockShortsScroll = val == "1"; break;
                        case "locked": s.Locked = val == "1"; break;
                        case "pinHash": s.PinHash = val; break;
                        case "appMode":
                            s.AppMode = (val == ModeOff || val == ModeTimerOff) ? val : ModeOn;
                            break;
                        case "timerDay": s.TimerDay = val; break;
                        case "grantedMinutes": s.GrantedMinutes = ParseInt(val, 10); break;
                        case "remainingSeconds": s.RemainingSeconds = ParseInt(val, 600); break;
                    }
                }
            }
            catch (Exception)
            {
                // 설정 파일이 깨졌으면 기본값으로 시작합니다.
            }
            return s;
        }

        public void Save()
        {
            try
            {
                List<string> lines = new List<string>();
                lines.Add("# 유튜브 도파민 지킴이 설정 (직접 고치지 않아도 됩니다)");
                lines.Add("hideSidebar=" + B(HideSidebar));
                lines.Add("expandPlayer=" + B(ExpandPlayer));
                lines.Add("hideEndscreen=" + B(HideEndscreen));
                lines.Add("hidePause=" + B(HidePause));
                lines.Add("blockShortsScroll=" + B(BlockShortsScroll));
                lines.Add("locked=" + B(Locked));
                lines.Add("pinHash=" + (PinHash == null ? "" : PinHash));
                lines.Add("appMode=" + (AppMode == null ? ModeOn : AppMode));
                lines.Add("timerDay=" + (TimerDay == null ? "" : TimerDay));
                lines.Add("grantedMinutes=" + GrantedMinutes.ToString(CultureInfo.InvariantCulture));
                lines.Add("remainingSeconds=" + RemainingSeconds.ToString(CultureInfo.InvariantCulture));
                File.WriteAllLines(FilePath, lines.ToArray(), Encoding.UTF8);
            }
            catch (Exception)
            {
                // 저장 실패해도 앱 동작은 계속합니다.
            }
        }

        private static string B(bool v) { return v ? "1" : "0"; }

        private static int ParseInt(string text, int fallback)
        {
            int v;
            if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) return v;
            return fallback;
        }

        /// <summary>주입 스크립트에 넘길 JSON 문자열.</summary>
        public string ToJson()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{");
            sb.Append("\"hideSidebar\":").Append(J(HideSidebar)).Append(",");
            sb.Append("\"expandPlayer\":").Append(J(ExpandPlayer)).Append(",");
            sb.Append("\"hideEndscreen\":").Append(J(HideEndscreen)).Append(",");
            sb.Append("\"hidePause\":").Append(J(HidePause)).Append(",");
            sb.Append("\"blockShortsScroll\":").Append(J(BlockShortsScroll)).Append(",");
            sb.Append("\"locked\":").Append(J(Locked));
            sb.Append("}");
            return sb.ToString();
        }

        private static string J(bool v) { return v ? "true" : "false"; }

        public static string Sha256(string text)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                {
                    sb.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                }
                return sb.ToString();
            }
        }
    }
}
