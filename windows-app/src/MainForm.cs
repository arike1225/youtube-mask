using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace YoutubeMask
{
    public class MainForm : Form
    {
        // popup.html 과 같은 색을 씁니다.
        public static readonly Color Ink = ColorTranslator.FromHtml("#191216");
        public static readonly Color Stage = ColorTranslator.FromHtml("#221A1F");
        public static readonly Color Edge = ColorTranslator.FromHtml("#3A2B32");
        public static readonly Color Paper = ColorTranslator.FromHtml("#F3ECE4");
        public static readonly Color Muted = ColorTranslator.FromHtml("#9C888F");
        public static readonly Color Brass = ColorTranslator.FromHtml("#D8A33C");
        public static readonly Color Danger = ColorTranslator.FromHtml("#E4574C");

        private const string HomeUrl = "https://www.youtube.com/";

        private WebView2 web;
        private Panel bar;
        private Button btnBack, btnForward, btnReload, btnHome, btnMask, btnOptions, btnLock, btnAdmin;

        // 하루 시청 시간(타이머)
        private Label lblClock;
        private Button btnAdd10, btnAdd30, btnAdd60;
        private System.Windows.Forms.Timer tick;
        private BlockScreen blockScreen;
        private bool videoPlaying;       // 영상이 실제로 재생 중일 때만 true — 이때만 시간이 줄어듭니다.
        private bool blocked;
        private string blockedFromUrl;
        private int secondsSinceSave;

        private Settings st;
        private string startUrl = HomeUrl;
        private string injectTemplate;
        private string injectedScriptId;

        private DateTime lastRecovery = DateTime.MinValue;
        private bool hadRealPage;
        private bool isFullscreen;
        private Rectangle savedBounds;
        private FormWindowState savedState;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        public MainForm() : this(null) { }

        public MainForm(string startUrl)
        {
            st = Settings.Load();
            Viewing.RolloverIfNeeded(st, DateTime.Now);   // 날짜가 바뀌었으면 오늘치를 새로 시작
            st.Save();

            if (!string.IsNullOrEmpty(startUrl) && IsAllowedHost(startUrl)) this.startUrl = startUrl;

            Text = "유튜브 도파민 지킴이";
            BackColor = Ink;
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(1000, 520);
            Size = new Size(1280, 820);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch (Exception) { }

            BuildUi();
            UpdateChrome();
            UpdateTimerUi();

            // 이미 시간을 다 쓴 상태로 켰다면 바로 하얀 화면을 보여줍니다.
            if (st.TimerEnabled && Viewing.TimeUp(st)) EnterBlock();

            tick = new System.Windows.Forms.Timer();
            tick.Interval = 1000;
            tick.Tick += OnTick;
            tick.Start();

            InitWebViewAsync();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int dark = 1;
                DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int));
            }
            catch (Exception) { }

            // 두 번째 실행이 이 창을 찾을 수 있도록 표시해 둡니다.
            try { SingleInstance.Mark(Handle); }
            catch (Exception) { }
        }

        /// <summary>크롬에서 유튜브를 눌렀을 때, 이미 떠 있는 이 창이 주소를 받아 엽니다.</summary>
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == SingleInstance.WM_COPYDATA)
            {
                try
                {
                    SingleInstance.CopyDataStruct data = (SingleInstance.CopyDataStruct)
                        Marshal.PtrToStructure(m.LParam, typeof(SingleInstance.CopyDataStruct));

                    if (data.dwData == SingleInstance.MessageId && data.cbData > 0)
                    {
                        string url = Marshal.PtrToStringUni(data.lpData, data.cbData / 2);
                        if (url != null) url = url.TrimEnd('\0');
                        OpenFromOutside(url);
                    }
                }
                catch (Exception) { }

                m.Result = new IntPtr(1);
                return;
            }

            base.WndProc(ref m);
        }

        private void OpenFromOutside(string url)
        {
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            BringToFront();

            // 시청 시간이 끝났으면 주소를 열지 않고 하얀 화면만 보여줍니다.
            if (blocked)
            {
                UpdateBlockText();
                blockScreen.BringToFront();
                return;
            }

            if (web == null || web.CoreWebView2 == null) return;
            if (string.IsNullOrEmpty(url) || !IsAllowedHost(url)) return;

            web.CoreWebView2.Navigate(url);
        }

        // ------------------------------------------------------------------ UI

        private void BuildUi()
        {
            bar = new Panel();
            bar.Dock = DockStyle.Top;
            bar.Height = 48;
            bar.BackColor = Stage;
            bar.Padding = new Padding(8, 7, 8, 7);

            FlowLayoutPanel right = new FlowLayoutPanel();
            right.Dock = DockStyle.Right;
            right.FlowDirection = FlowDirection.RightToLeft;
            right.AutoSize = true;
            right.WrapContents = false;
            right.BackColor = Stage;

            FlowLayoutPanel left = new FlowLayoutPanel();
            left.Dock = DockStyle.Left;
            left.FlowDirection = FlowDirection.LeftToRight;
            left.AutoSize = true;
            left.WrapContents = false;
            left.BackColor = Stage;

            btnBack = NavButton("◀", "뒤로");
            btnForward = NavButton("▶", "앞으로");
            btnReload = NavButton("⟳", "새로고침");
            btnHome = NavButton("⌂", "유튜브 첫 화면");

            btnBack.Click += delegate { if (web.CoreWebView2 != null && web.CoreWebView2.CanGoBack) web.CoreWebView2.GoBack(); };
            btnForward.Click += delegate { if (web.CoreWebView2 != null && web.CoreWebView2.CanGoForward) web.CoreWebView2.GoForward(); };
            btnReload.Click += delegate { if (web.CoreWebView2 != null) web.CoreWebView2.Reload(); };
            btnHome.Click += delegate { if (web.CoreWebView2 != null) web.CoreWebView2.Navigate(HomeUrl); };

            left.Controls.Add(btnBack);
            left.Controls.Add(btnForward);
            left.Controls.Add(btnReload);
            left.Controls.Add(btnHome);

            btnMask = TextButton("Curtain", 132);
            btnMask.Click += delegate { ToggleMask(); };

            btnOptions = TextButton("⚙ 설정", 92);
            btnOptions.Click += delegate { OpenOptions(); };

            btnLock = TextButton("🔓 잠금", 108);
            btnLock.Click += delegate { OpenLock(); };

            // 관리자 모드는 잠금 중에도 열립니다 — PIN 이 곧 인증이기 때문입니다.
            btnAdmin = TextButton("🛡 관리자", 96);
            btnAdmin.Click += delegate { OpenAdmin(); };

            // ---- 타이머 (Curtain 버튼 앞쪽에 놓입니다) ----
            lblClock = new Label();
            lblClock.AutoSize = false;
            lblClock.Width = 96;
            lblClock.Height = 34;
            lblClock.Margin = new Padding(3, 0, 6, 0);
            lblClock.TextAlign = ContentAlignment.MiddleCenter;
            lblClock.Font = clockOnFont;
            lblClock.ForeColor = Paper;
            lblClock.BackColor = Ink;

            btnAdd10 = TimerButton("+10분");
            btnAdd10.Click += delegate { AddTime(10); };

            btnAdd30 = TimerButton("+30분");
            btnAdd30.Click += delegate { AddTime(30); };

            btnAdd60 = TimerButton("+1시간");
            btnAdd60.Click += delegate { AddTime(60); };

            // RightToLeft 흐름이라 먼저 넣은 것이 가장 오른쪽에 놓입니다.
            // 화면에서 보이는 순서: [남은시간][+10분][+30분][+1시간][Curtain][설정][잠금][관리자]
            right.Controls.Add(btnAdmin);
            right.Controls.Add(btnLock);
            right.Controls.Add(btnOptions);
            right.Controls.Add(btnMask);
            right.Controls.Add(btnAdd60);
            right.Controls.Add(btnAdd30);
            right.Controls.Add(btnAdd10);
            right.Controls.Add(lblClock);

            bar.Controls.Add(right);
            bar.Controls.Add(left);

            web = new WebView2();
            web.Dock = DockStyle.Fill;
            web.DefaultBackgroundColor = Ink;

            blockScreen = new BlockScreen();
            blockScreen.Visible = false;

            Controls.Add(web);
            Controls.Add(bar);
            Controls.Add(blockScreen);
        }

        private Button BaseButton(string text, int width)
        {
            Button b = new Button();
            b.Text = text;
            b.Width = width;
            b.Height = 34;
            b.Margin = new Padding(3, 0, 3, 0);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.BorderColor = Edge;
            b.FlatAppearance.MouseOverBackColor = Edge;
            b.BackColor = Stage;
            b.ForeColor = Paper;
            b.Cursor = Cursors.Hand;
            b.UseVisualStyleBackColor = false;
            b.TabStop = false;
            return b;
        }

        private Button NavButton(string glyph, string tip)
        {
            Button b = BaseButton(glyph, 40);
            b.Font = new Font("Segoe UI Symbol", 10.5f);
            ToolTip t = new ToolTip();
            t.SetToolTip(b, tip);
            return b;
        }

        private Button TextButton(string text, int width)
        {
            Button b = BaseButton(text, width);
            b.Font = new Font("Malgun Gothic", 9.5f, FontStyle.Bold);
            return b;
        }

        private Button TimerButton(string text)
        {
            Button b = BaseButton(text, 62);
            b.Font = new Font("Malgun Gothic", 9f, FontStyle.Bold);
            b.Margin = new Padding(2, 0, 2, 0);
            return b;
        }

        /// <summary>버튼 모양을 현재 설정 상태에 맞춥니다.</summary>
        private void UpdateChrome()
        {
            bool on = st.Locked || st.HideSidebar;

            btnMask.Text = on ? "Curtain 켜짐" : "Curtain 꺼짐";
            btnMask.BackColor = on ? Brass : Stage;
            btnMask.ForeColor = on ? Ink : Muted;
            btnMask.FlatAppearance.BorderColor = on ? Brass : Edge;
            btnMask.Enabled = !st.Locked;

            btnOptions.Enabled = !st.Locked;
            btnOptions.ForeColor = st.Locked ? Muted : Paper;

            btnLock.Text = st.Locked ? "🔒 잠금 켜짐" : "🔓 잠금";
            btnLock.ForeColor = st.Locked ? Danger : Paper;
            btnLock.FlatAppearance.BorderColor = st.Locked ? Danger : Edge;

            // 타이머를 꺼 두었으면 관리자 버튼을 눈에 띄게 해 둡니다.
            btnAdmin.ForeColor = st.TimerEnabled ? Paper : Brass;
            btnAdmin.FlatAppearance.BorderColor = st.TimerEnabled ? Edge : Brass;

            string title = "유튜브 도파민 지킴이";
            if (st.Locked) title += " — 잠금 켜짐";
            if (!st.TimerEnabled) title += " — 타이머 꺼짐";
            Text = title;
        }

        // ---------------------------------------------------------- 하루 시청 시간

        private void OnTick(object sender, EventArgs e)
        {
            // 자정을 넘겼으면 오늘치를 새로 시작하고 다시 볼 수 있게 합니다.
            if (Viewing.RolloverIfNeeded(st, DateTime.Now))
            {
                st.Save();
                UpdateTimerUi();
                if (blocked) LeaveBlock();
                return;
            }

            // 영상이 재생 중일 때만 줄어듭니다. 멈춰 두면 타이머도 멈춥니다.
            // (관리자 모드에서 타이머를 껐으면 아예 세지 않습니다.)
            if (st.TimerEnabled && !blocked && videoPlaying && st.RemainingSeconds > 0)
            {
                st.RemainingSeconds--;

                // 매번 파일에 쓰지 않고 15초에 한 번만 저장합니다.
                if (++secondsSinceSave >= 15)
                {
                    secondsSinceSave = 0;
                    st.Save();
                }

                if (st.RemainingSeconds <= 0)
                {
                    st.Save();
                    EnterBlock();
                }
            }

            UpdateTimerUi();
        }

        private void AddTime(int minutes)
        {
            if (!Viewing.Add(st, minutes)) return;   // 하루 한도(1시간 30분)를 넘으면 무시
            st.Save();

            if (blocked && st.RemainingSeconds > 0) LeaveBlock();
            UpdateTimerUi();
        }

        private void UpdateTimerUi()
        {
            if (!st.TimerEnabled)
            {
                // 관리자 모드에서 타이머를 꺼 둔 상태 — 시간을 세지 않습니다.
                lblClock.Font = clockOffFont;
                lblClock.Text = "타이머 꺼짐";
                lblClock.ForeColor = Muted;
                timerTips.SetToolTip(lblClock, "관리자 모드에서 타이머를 꺼 두었습니다. 시청 시간 제한이 없습니다.");
            }
            else
            {
                lblClock.Font = clockOnFont;
                lblClock.Text = Viewing.FormatClock(st.RemainingSeconds);

                if (!videoPlaying)
                {
                    // 멈춰 있는 동안 — 흐리게 보여주고 시간이 줄지 않는다는 것을 알려줍니다.
                    lblClock.ForeColor = Muted;
                    timerTips.SetToolTip(lblClock, "영상이 재생되는 동안에만 시간이 줄어듭니다. (지금은 멈춤)");
                }
                else
                {
                    lblClock.ForeColor = st.RemainingSeconds <= 60 ? Danger
                                       : (st.RemainingSeconds <= 300 ? Brass : Paper);
                    timerTips.SetToolTip(lblClock, "오늘 남은 시청 시간 (부여 "
                        + Viewing.FormatMinutes(st.GrantedMinutes) + " / 최대 "
                        + Viewing.FormatMinutes(Viewing.MaxMinutes) + ")");
                }
            }

            SetAddButton(btnAdd10, 10);
            SetAddButton(btnAdd30, 30);
            SetAddButton(btnAdd60, 60);

            if (blocked) UpdateBlockText();
        }

        private void SetAddButton(Button b, int minutes)
        {
            bool ok = st.TimerEnabled && Viewing.CanAdd(st, minutes);
            b.Enabled = ok;
            b.ForeColor = ok ? Paper : Edge;
            b.FlatAppearance.BorderColor = ok ? Edge : Stage;

            int left = Viewing.MinutesLeftToGrant(st);
            string tip;
            if (!st.TimerEnabled) tip = "타이머를 꺼 두어 시간을 더할 필요가 없습니다.";
            else if (ok) tip = minutes + "분을 더합니다. (오늘 " + Viewing.FormatMinutes(left) + " 더 가능)";
            else tip = "오늘 한도 " + Viewing.FormatMinutes(Viewing.MaxMinutes) + " 를 넘어서 더할 수 없습니다.";
            timerTips.SetToolTip(b, tip);
        }

        private readonly ToolTip timerTips = new ToolTip();
        private readonly Font clockOnFont = new Font("Consolas", 13f, FontStyle.Bold);
        private readonly Font clockOffFont = new Font("Malgun Gothic", 9.5f, FontStyle.Bold);

        /// <summary>시간이 다 되어 하얀 화면으로 덮습니다.</summary>
        private void EnterBlock()
        {
            if (blocked) return;
            blocked = true;
            videoPlaying = false;

            // 소리까지 멈추도록 빈 페이지로 보냅니다. 돌아올 주소는 기억해 둡니다.
            if (web != null && web.CoreWebView2 != null)
            {
                string src = web.CoreWebView2.Source;
                if (!string.IsNullOrEmpty(src) && IsAllowedHost(src)) blockedFromUrl = src;
                try { web.CoreWebView2.Navigate("about:blank"); }
                catch (Exception) { }
            }

            UpdateBlockText();
            LayoutBlockScreen();
            blockScreen.Visible = true;
            blockScreen.BringToFront();
        }

        /// <summary>시간이 다시 생겨 하얀 화면을 걷습니다.</summary>
        private void LeaveBlock()
        {
            if (!blocked) return;
            blocked = false;
            blockScreen.Visible = false;

            if (web != null && web.CoreWebView2 != null)
            {
                string back = !string.IsNullOrEmpty(blockedFromUrl) ? blockedFromUrl : HomeUrl;
                blockedFromUrl = null;
                try { web.CoreWebView2.Navigate(back); }
                catch (Exception) { }
            }
        }

        private void UpdateBlockText()
        {
            DateTime now = DateTime.Now;

            if (Viewing.BlockedUntilTomorrow(st))
            {
                // 오늘 1시간 30분을 다 썼습니다 → 내일 0시까지
                DateTime open = Viewing.NextMidnight(now);

                blockScreen.Full = true;
                blockScreen.Headline = "오늘의 시청 시간이 끝났어요";
                blockScreen.DateLine = Viewing.FormatDate(open) + " 0시 이후 볼 수 있습니다";
                blockScreen.WaitLine = Viewing.FormatSpan(open - now) + " 후에 시청하실 수 있습니다";
                blockScreen.CheerLine = "건강한 도파민을 지켜주세요";
            }
            else
            {
                // 아직 오늘 더할 수 있습니다 → 위 막대는 남겨 둡니다.
                int left = Viewing.MinutesLeftToGrant(st);

                blockScreen.Full = false;
                blockScreen.Headline = "시청 시간이 끝났어요";
                blockScreen.DateLine = "위쪽 +10분 · +30분 · +1시간 으로 이어서 볼 수 있어요";
                blockScreen.WaitLine = "오늘 더할 수 있는 시간은 " + Viewing.FormatMinutes(left)
                                       + " 입니다 (하루 최대 " + Viewing.FormatMinutes(Viewing.MaxMinutes) + ")";
                blockScreen.CheerLine = "건강한 도파민을 지켜주세요";
            }

            LayoutBlockScreen();
            blockScreen.Invalidate();
        }

        private void LayoutBlockScreen()
        {
            if (blockScreen == null) return;

            int top = (blockScreen.Full || isFullscreen || !bar.Visible) ? 0 : bar.Height;
            blockScreen.Bounds = new Rectangle(0, top, ClientSize.Width, ClientSize.Height - top);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutBlockScreen();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            Log.Trace("창 닫힘 (이유: " + e.CloseReason + ")");
            st.Save();   // 남은 시간을 잃지 않도록 끌 때 저장합니다.
            base.OnFormClosing(e);
        }

        // -------------------------------------------------------------- WebView2

        private async void InitWebViewAsync()
        {
            try
            {
                string userData = Path.Combine(Settings.DataDir, "WebView2");
                Directory.CreateDirectory(userData);

                CoreWebView2Environment env = await CoreWebView2Environment.CreateAsync(null, userData);
                await web.EnsureCoreWebView2Async(env);

                CoreWebView2 core = web.CoreWebView2;

                core.Settings.AreDefaultContextMenusEnabled = true;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.IsSwipeNavigationEnabled = false;

                core.ContainsFullScreenElementChanged += delegate
                {
                    SetFullscreen(core.ContainsFullScreenElement);
                };

                // 페이지에서 '영상이 재생되기 시작했다'는 신호를 받습니다(타이머 시작).
                core.WebMessageReceived += CoreOnWebMessageReceived;

                core.NavigationStarting += CoreOnNavigationStarting;
                core.NewWindowRequested += CoreOnNewWindowRequested;
                core.NavigationCompleted += CoreOnNavigationCompleted;
                core.HistoryChanged += delegate { UpdateNavButtons(); };
                core.DocumentTitleChanged += delegate { UpdateNavButtons(); };

                // 로그인 절차가 창을 닫으려 할 때(구글 로그인 마지막 단계 등)
                // 앱을 닫는 대신 유튜브 첫 화면으로 돌아갑니다.
                core.WindowCloseRequested += delegate { RecoverToHome(); };

                ApplyLockToBrowser();
                await PushScriptAsync();

                // 시간이 다 된 상태면 유튜브를 열지 않습니다(하얀 화면만 보여줍니다).
                core.Navigate(blocked ? "about:blank" : startUrl);
            }
            catch (Exception ex)
            {
                Log.Error("WebView2 시작 실패", ex);
                MessageBox.Show(
                    "브라우저 엔진(WebView2)을 시작하지 못했습니다.\r\n\r\n" + ex.Message,
                    "유튜브 도파민 지킴이", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
            }
        }

        /// <summary>첫 영상이 재생되면 그때부터 타이머를 셉니다.</summary>
        private void CoreOnWebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            string message = null;
            try { message = e.TryGetWebMessageAsString(); }
            catch (Exception) { return; }

            bool playing;
            if (message == "ysc:playing")     playing = true;
            else if (message == "ysc:paused") playing = false;
            else return;

            if (playing == videoPlaying) return;

            videoPlaying = playing;
            UpdateTimerUi();
        }

        private void UpdateNavButtons()
        {
            if (web.CoreWebView2 == null) return;
            btnBack.Enabled = web.CoreWebView2.CanGoBack;
            btnForward.Enabled = web.CoreWebView2.CanGoForward;
            btnBack.ForeColor = btnBack.Enabled ? Paper : Edge;
            btnForward.ForeColor = btnForward.Enabled ? Paper : Edge;
        }

        /// <summary>잠금 중에는 개발자도구·단축키로 CSS 를 지우지 못하게 막습니다.</summary>
        private void ApplyLockToBrowser()
        {
            if (web.CoreWebView2 == null) return;
            web.CoreWebView2.Settings.AreDevToolsEnabled = !st.Locked;
            web.CoreWebView2.Settings.AreBrowserAcceleratorKeysEnabled = !st.Locked;
        }

        // 잠금 중에는 유튜브(및 로그인에 필요한 구글) 밖으로 나가지 못하게 합니다.
        private void CoreOnNavigationStarting(object sender, CoreWebView2NavigationStartingEventArgs e)
        {
            // 새 페이지가 뜨는 동안은 멈춘 것으로 봅니다. 재생이 시작되면 페이지가 다시 알려줍니다.
            videoPlaying = false;

            // 시청 시간이 끝났으면 어떤 유튜브 주소도 열지 않습니다.
            if (blocked)
            {
                if (e.Uri != null && e.Uri.StartsWith("about:", StringComparison.OrdinalIgnoreCase)) return;
                e.Cancel = true;
                return;
            }

            if (!st.Locked) return;

            // ⚠️ 리다이렉트 도중에는 절대 끊지 않습니다.
            //    구글 로그인은 여러 번 자동으로 주소를 넘겨가며 끝나는데, 그 중간을 끊으면
            //    앞 화면은 이미 사라진 뒤라 '빈 흰 화면' 만 남습니다.
            //    (밖으로 나가는 것은 아래 NavigationCompleted 에서 되돌립니다.)
            if (e.IsRedirected) return;

            if (!IsAllowedHost(e.Uri)) e.Cancel = true;
        }

        private void CoreOnNavigationCompleted(object sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            UpdateNavButtons();
            if (web.CoreWebView2 == null) return;
            if (blocked) return;   // 하얀 화면 중에는 되돌리기 동작을 하지 않습니다.

            string src = web.CoreWebView2.Source;

            // 로그인이 끝난 뒤 빈 화면(about:blank)에 머무는 경우 → 첫 화면으로.
            // (앱을 막 켰을 때의 빈 화면은 정상이므로 건드리지 않습니다.)
            if (string.IsNullOrEmpty(src) || src == "about:blank")
            {
                if (hadRealPage) RecoverToHome();
                return;
            }
            hadRealPage = true;

            // 리다이렉트를 타고 유튜브 밖으로 나간 경우 → 첫 화면으로 되돌립니다.
            if (st.Locked && !IsAllowedHost(src)) RecoverToHome();
        }

        /// <summary>되풀이(무한 이동)를 막으면서 유튜브 첫 화면으로 돌아갑니다.</summary>
        private void RecoverToHome()
        {
            if (web.CoreWebView2 == null) return;
            if ((DateTime.UtcNow - lastRecovery).TotalSeconds < 3) return;
            lastRecovery = DateTime.UtcNow;
            web.CoreWebView2.Navigate(HomeUrl);
        }

        private void CoreOnNewWindowRequested(object sender, CoreWebView2NewWindowRequestedEventArgs e)
        {
            // 새 창 대신 현재 창에서 엽니다(잠금 중에는 유튜브 밖 주소는 무시).
            e.Handled = true;
            if (st.Locked && !IsAllowedHost(e.Uri)) return;
            if (web.CoreWebView2 != null) web.CoreWebView2.Navigate(e.Uri);
        }

        private static bool IsAllowedHost(string uri)
        {
            Uri u;
            if (!Uri.TryCreate(uri, UriKind.Absolute, out u)) return false;

            // 로그인 절차가 잠깐 거쳐가는 빈 페이지는 허용합니다.
            if (u.Scheme == "about" || u.Scheme == "data") return true;
            if (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps) return false;

            string h = u.Host.ToLowerInvariant();
            string[] allowed = {
                "youtube.com", "youtu.be", "youtube-nocookie.com", "ytimg.com", "googlevideo.com",
                "google.com", "gstatic.com", "googleusercontent.com", "googleapis.com", "ggpht.com"
            };
            for (int i = 0; i < allowed.Length; i++)
            {
                if (h == allowed[i] || h.EndsWith("." + allowed[i])) return true;
            }

            // 구글은 나라별 주소(google.co.kr, google.de …)로도 로그인 절차를 넘깁니다.
            if (h == "google" || h.StartsWith("google.")) return true;
            if (h.StartsWith("www.google.") || h.StartsWith("accounts.google.")) return true;

            return false;
        }

        // ------------------------------------------------------------- 주입 스크립트

        private string BuildScript()
        {
            if (injectTemplate == null)
            {
                injectTemplate = Embedded.ReadTextResource("YoutubeMask.inject.js");
            }
            string css = Embedded.ReadTextResource("YoutubeMask.hide.css");
            return injectTemplate
                .Replace("__YSC_CSS__", EscapeJsString(css))
                .Replace("__YSC_SETTINGS__", st.ToJson());
        }

        private static string EscapeJsString(string s)
        {
            StringBuilder sb = new StringBuilder(s.Length + 64);
            foreach (char c in s)
            {
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        // 제어문자와 줄바꿈으로 취급되는 U+2028/U+2029 는 코드로 바꿉니다.
                        if (c < ' ' || (int)c == 0x2028 || (int)c == 0x2029)
                        {
                            sb.Append("\\u").Append(((int)c).ToString("x4"));
                        }
                        else sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }

        /// <summary>새로 여는 문서와 지금 보고 있는 문서 양쪽에 설정을 반영합니다.</summary>
        private async Task PushScriptAsync()
        {
            if (web.CoreWebView2 == null) return;
            string js = BuildScript();

            if (injectedScriptId != null)
            {
                try { web.CoreWebView2.RemoveScriptToExecuteOnDocumentCreated(injectedScriptId); }
                catch (Exception) { }
            }
            injectedScriptId = await web.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(js);

            try { await web.CoreWebView2.ExecuteScriptAsync(js); }
            catch (Exception) { }
        }

        private async void ApplyAndSave()
        {
            st.Save();
            UpdateChrome();
            ApplyLockToBrowser();
            await PushScriptAsync();
        }

        // ----------------------------------------------------------------- 동작

        private void ToggleMask()
        {
            if (st.Locked) return;
            st.HideSidebar = !st.HideSidebar;
            ApplyAndSave();
        }

        private void OpenOptions()
        {
            if (st.Locked) return;
            using (OptionsDialog dlg = new OptionsDialog(st))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK) ApplyAndSave();
            }
        }

        private void OpenLock()
        {
            using (LockDialog dlg = new LockDialog(st))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK) ApplyAndSave();
            }
        }

        /// <summary>관리자 모드 — PIN 을 확인한 뒤 앱 켜기 / 타이머 끄기 / 앱 끄기 를 고릅니다.</summary>
        private void OpenAdmin()
        {
            using (PinGateDialog gate = new PinGateDialog(st))
            {
                if (gate.ShowDialog(this) != DialogResult.OK) return;
                if (gate.PinCreated) st.Save();
            }

            string before = st.AppMode;
            using (AdminDialog dlg = new AdminDialog(st))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
            }
            if (st.AppMode == before) return;

            st.Save();

            if (st.AppOff)
            {
                MessageBox.Show(
                    "앱을 껐습니다. 이제 브라우저에서 유튜브를 그대로 볼 수 있습니다.\r\n\r\n" +
                    "다시 켜려면 이 앱을 실행하고 관리자 PIN 을 입력하세요.",
                    "유튜브 도파민 지킴이", MessageBoxButtons.OK, MessageBoxIcon.Information);
                Close();
                return;
            }

            // 타이머를 껐으면 하얀 화면을 걷고, 다시 켰으면 필요할 때 덮습니다.
            if (!st.TimerEnabled && blocked) LeaveBlock();
            else if (st.TimerEnabled && Viewing.TimeUp(st)) EnterBlock();

            UpdateChrome();
            UpdateTimerUi();
        }

        private void SetFullscreen(bool on)
        {
            if (on == isFullscreen) return;
            isFullscreen = on;

            if (on)
            {
                savedState = WindowState;
                savedBounds = Bounds;
                bar.Visible = false;
                FormBorderStyle = FormBorderStyle.None;
                WindowState = FormWindowState.Normal;
                Bounds = Screen.FromControl(this).Bounds;
            }
            else
            {
                FormBorderStyle = FormBorderStyle.Sizable;
                bar.Visible = true;
                WindowState = savedState;
                if (savedState == FormWindowState.Normal) Bounds = savedBounds;
            }

            LayoutBlockScreen();
            if (blocked) blockScreen.BringToFront();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            // Alt + Shift + H : Curtain 켜기/끄기 (잠금 중에는 동작 안 함)
            if (keyData == (Keys.Alt | Keys.Shift | Keys.H))
            {
                ToggleMask();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
