using System;
using System.Drawing;
using System.Windows.Forms;

namespace YoutubeMask
{
    /// <summary>공통 어두운 테마 대화상자.</summary>
    public class DarkDialog : Form
    {
        protected DarkDialog(string title, int width, int height)
        {
            Text = title;
            BackColor = MainForm.Ink;
            ForeColor = MainForm.Paper;
            Font = new Font("Malgun Gothic", 9.5f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(width, height);
        }

        protected static Label Caption(string text, int x, int y, int w, Color color, FontStyle style, float size)
        {
            Label l = new Label();
            l.Text = text;
            l.Location = new Point(x, y);
            l.AutoSize = true;
            l.MaximumSize = new Size(w, 0);
            l.ForeColor = color;
            l.Font = new Font("Malgun Gothic", size, style);
            return l;
        }

        protected static Button Action(string text, int x, int y, int w, Color back, Color fore)
        {
            Button b = new Button();
            b.Text = text;
            b.SetBounds(x, y, w, 36);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = back;
            b.ForeColor = fore;
            b.Font = new Font("Malgun Gothic", 9.5f, FontStyle.Bold);
            b.Cursor = Cursors.Hand;
            b.UseVisualStyleBackColor = false;
            return b;
        }

        protected static TextBox Pin(int x, int y, int w)
        {
            TextBox t = new TextBox();
            t.SetBounds(x, y, w, 28);
            t.UseSystemPasswordChar = true;
            t.MaxLength = 12;
            t.BackColor = MainForm.Stage;
            t.ForeColor = MainForm.Paper;
            t.BorderStyle = BorderStyle.FixedSingle;
            t.Font = new Font("Malgun Gothic", 11f);
            return t;
        }
    }

    /// <summary>확장프로그램 팝업의 4가지 항목을 그대로 옮긴 설정 창.</summary>
    public class OptionsDialog : DarkDialog
    {
        private readonly Settings st;
        private readonly CheckBox cbSidebar, cbExpand, cbEndscreen, cbPause, cbShorts;

        public OptionsDialog(Settings settings)
            : base("Curtain 설정", 400, 372)
        {
            st = settings;

            cbSidebar = Check("오른쪽 추천 목록 Curtain", "영상 옆에 줄줄이 뜨는 다음 영상 목록을 덮습니다.", 18, st.HideSidebar);
            cbExpand = Check("빈자리만큼 영상 키우기", "가려진 자리를 영상이 채웁니다.", 76, st.ExpandPlayer);
            cbEndscreen = Check("영상 끝 추천 화면 Curtain", "재생이 끝나면 뜨는 썸네일 격자와 카드를 덮습니다.", 134, st.HideEndscreen);
            cbPause = Check("일시정지 추천 Curtain", "멈췄을 때 영상 위로 올라오는 추천을 덮습니다.", 192, st.HidePause);
            cbShorts = Check("쇼츠 연속 시청 막기", "쇼츠 시청 중 다음 쇼츠로 넘기는 것을 막습니다.", 250, st.BlockShortsScroll);

            cbSidebar.CheckedChanged += delegate { SyncExpand(); };
            SyncExpand();

            Button ok = Action("저장", 214, 322, 78, MainForm.Brass, MainForm.Ink);
            Button cancel = Action("취소", 302, 322, 78, MainForm.Stage, MainForm.Paper);

            ok.Click += delegate
            {
                st.HideSidebar = cbSidebar.Checked;
                st.ExpandPlayer = cbExpand.Checked;
                st.HideEndscreen = cbEndscreen.Checked;
                st.HidePause = cbPause.Checked;
                st.BlockShortsScroll = cbShorts.Checked;
                DialogResult = DialogResult.OK;
                Close();
            };
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };

            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
        }

        private CheckBox Check(string label, string desc, int y, bool value)
        {
            CheckBox c = new CheckBox();
            c.Text = label;
            c.Checked = value;
            c.SetBounds(18, y, 360, 22);
            c.ForeColor = MainForm.Paper;
            c.Font = new Font("Malgun Gothic", 10f, FontStyle.Bold);
            c.FlatStyle = FlatStyle.Flat;
            c.BackColor = MainForm.Ink;
            c.FlatAppearance.BorderSize = 0;
            c.FlatAppearance.CheckedBackColor = MainForm.Brass;
            Controls.Add(c);

            Label d = Caption(desc, 38, y + 24, 340, MainForm.Muted, FontStyle.Regular, 8.5f);
            Controls.Add(d);
            return c;
        }

        private void SyncExpand()
        {
            cbExpand.Enabled = cbSidebar.Checked;
            cbExpand.ForeColor = cbSidebar.Checked ? MainForm.Paper : MainForm.Edge;
        }
    }

    /// <summary>
    /// 관리자 모드로 들어가기 전 PIN 확인 창.
    /// 잠금과 같은 PIN 하나를 씁니다. 아직 PIN 이 없으면 여기서 만듭니다.
    /// </summary>
    public class PinGateDialog : DarkDialog
    {
        private readonly Settings st;
        private readonly Label msg;

        /// <summary>이번에 PIN 을 새로 만들었으면 true (저장이 필요합니다).</summary>
        public bool PinCreated;

        public PinGateDialog(Settings settings)
            : base("관리자 모드", 400, 300)
        {
            st = settings;

            msg = Caption("", 18, 214, 364, MainForm.Danger, FontStyle.Regular, 9f);
            Controls.Add(msg);

            if (string.IsNullOrEmpty(st.PinHash)) BuildCreate();
            else BuildEnter();
        }

        private void BuildEnter()
        {
            Controls.Add(Caption("🛡 관리자 모드", 18, 18, 364, MainForm.Brass, FontStyle.Bold, 12f));
            Controls.Add(Caption(
                "잠금에 쓰는 PIN 과 같습니다. 관리자 모드에서는 타이머를 끄거나 앱 자체를 끌 수 있습니다.",
                18, 48, 364, MainForm.Muted, FontStyle.Regular, 9f));

            Controls.Add(Caption("PIN", 18, 118, 364, MainForm.Muted, FontStyle.Regular, 9f));
            TextBox pin = Pin(18, 140, 364);
            Controls.Add(pin);

            Button go = Action("들어가기", 18, 250, 180, MainForm.Brass, MainForm.Ink);
            Button cancel = Action("취소", 302, 250, 80, MainForm.Stage, MainForm.Paper);

            go.Click += delegate
            {
                string p = pin.Text.Trim();
                if (p.Length == 0) { Warn("PIN을 입력하세요."); return; }
                if (Settings.Sha256(p) != st.PinHash) { Warn("PIN이 올바르지 않습니다."); return; }

                DialogResult = DialogResult.OK;
                Close();
            };
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };

            Controls.Add(go);
            Controls.Add(cancel);
            AcceptButton = go;
            CancelButton = cancel;
        }

        private void BuildCreate()
        {
            Controls.Add(Caption("🛡 관리자 PIN 만들기", 18, 18, 364, MainForm.Brass, FontStyle.Bold, 12f));
            Controls.Add(Caption(
                "아직 PIN 이 없습니다. 여기서 만들면 잠금에도 같은 PIN 을 씁니다.",
                18, 48, 364, MainForm.Muted, FontStyle.Regular, 9f));

            Controls.Add(Caption("PIN 만들기 (4자리 이상)", 18, 96, 364, MainForm.Muted, FontStyle.Regular, 9f));
            TextBox pin1 = Pin(18, 118, 364);
            Controls.Add(pin1);

            Controls.Add(Caption("PIN 다시 입력", 18, 152, 364, MainForm.Muted, FontStyle.Regular, 9f));
            TextBox pin2 = Pin(18, 174, 364);
            Controls.Add(pin2);

            Button go = Action("만들고 들어가기", 18, 250, 180, MainForm.Brass, MainForm.Ink);
            Button cancel = Action("취소", 302, 250, 80, MainForm.Stage, MainForm.Paper);

            go.Click += delegate
            {
                string a = pin1.Text.Trim();
                string b = pin2.Text.Trim();
                if (a.Length < 4) { Warn("PIN은 4자리 이상이어야 합니다."); return; }
                if (a != b) { Warn("두 PIN이 서로 다릅니다."); return; }

                st.PinHash = Settings.Sha256(a);
                PinCreated = true;
                DialogResult = DialogResult.OK;
                Close();
            };
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };

            Controls.Add(go);
            Controls.Add(cancel);
            AcceptButton = go;
            CancelButton = cancel;
        }

        private void Warn(string text)
        {
            msg.Text = text;
            msg.BringToFront();
        }
    }

    /// <summary>관리자 모드 — 앱 켜기 / 타이머 끄기 / 앱 끄기 중 하나를 고릅니다.</summary>
    public class AdminDialog : DarkDialog
    {
        private readonly Settings st;
        private readonly RadioButton rbOn, rbTimerOff, rbOff;

        public AdminDialog(Settings settings)
            : base("관리자 모드", 430, 356)
        {
            st = settings;

            Controls.Add(Caption("🛡 관리자 모드", 18, 16, 394, MainForm.Brass, FontStyle.Bold, 12f));

            rbOn = Choice("App On — 앱 켜기",
                "모든 기능이 동작합니다. 시청 시간 타이머도 적용됩니다.",
                62, st.AppMode == Settings.ModeOn);

            rbTimerOff = Choice("Timer Off — 타이머 끄기",
                "Curtain과 쇼츠 막기는 그대로 두고, 시청 시간 제한만 적용하지 않습니다.",
                126, st.AppMode == Settings.ModeTimerOff);

            rbOff = Choice("App Off — 앱 끄기",
                "앱이 바로 종료되고, 크롬에서 유튜브에 들어가도 앱이 뜨지 않습니다. " +
                "다시 켜려면 이 앱을 실행하고 관리자 PIN 을 입력하세요.",
                190, st.AppMode == Settings.ModeOff);

            Button ok = Action("저장", 244, 302, 78, MainForm.Brass, MainForm.Ink);
            Button cancel = Action("취소", 332, 302, 78, MainForm.Stage, MainForm.Paper);

            ok.Click += delegate
            {
                if (rbOff.Checked) st.AppMode = Settings.ModeOff;
                else if (rbTimerOff.Checked) st.AppMode = Settings.ModeTimerOff;
                else st.AppMode = Settings.ModeOn;

                DialogResult = DialogResult.OK;
                Close();
            };
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };

            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
        }

        private RadioButton Choice(string label, string desc, int y, bool value)
        {
            RadioButton r = new RadioButton();
            r.Text = label;
            r.Checked = value;
            r.SetBounds(18, y, 394, 22);
            r.ForeColor = MainForm.Paper;
            r.Font = new Font("Malgun Gothic", 10f, FontStyle.Bold);
            r.FlatStyle = FlatStyle.Flat;
            r.BackColor = MainForm.Ink;
            r.FlatAppearance.BorderSize = 0;
            r.FlatAppearance.CheckedBackColor = MainForm.Brass;
            Controls.Add(r);

            Controls.Add(Caption(desc, 38, y + 24, 374, MainForm.Muted, FontStyle.Regular, 8.5f));
            return r;
        }
    }

    /// <summary>PIN 잠금 켜기 / 해제 창. PIN 은 SHA-256 해시로만 저장합니다.</summary>
    public class LockDialog : DarkDialog
    {
        private readonly Settings st;
        private readonly Label msg;

        public LockDialog(Settings settings)
            : base(settings.Locked ? "잠금 해제" : "잠금 켜기", 400, 300)
        {
            st = settings;

            msg = Caption("", 18, 222, 364, MainForm.Danger, FontStyle.Regular, 9f);
            Controls.Add(msg);

            if (st.Locked) BuildUnlock();
            else BuildSetup();
        }

        private void BuildSetup()
        {
            Controls.Add(Caption("🔐 잠금", 18, 18, 364, MainForm.Paper, FontStyle.Bold, 12f));
            Controls.Add(Caption(
                "잠금을 켜면 추천 목록 Curtain과 쇼츠 연속 시청 막기가 강제로 유지되고, 자녀는 PIN 없이 끄거나 " +
                "설정을 바꿀 수 없습니다. 개발자도구와 브라우저 단축키도 함께 막힙니다.",
                18, 48, 364, MainForm.Muted, FontStyle.Regular, 9f));

            Controls.Add(Caption("PIN 만들기 (4자리 이상)", 18, 108, 364, MainForm.Muted, FontStyle.Regular, 9f));
            TextBox pin1 = Pin(18, 130, 364);
            Controls.Add(pin1);

            Controls.Add(Caption("PIN 다시 입력", 18, 166, 364, MainForm.Muted, FontStyle.Regular, 9f));
            TextBox pin2 = Pin(18, 188, 364);
            Controls.Add(pin2);

            Button go = Action("잠금 켜기", 18, 250, 180, MainForm.Brass, MainForm.Ink);
            Button cancel = Action("취소", 302, 250, 80, MainForm.Stage, MainForm.Paper);

            go.Click += delegate
            {
                string a = pin1.Text.Trim();
                string b = pin2.Text.Trim();
                if (a.Length < 4) { Warn("PIN은 4자리 이상이어야 합니다."); return; }
                if (a != b) { Warn("두 PIN이 서로 다릅니다."); return; }

                st.PinHash = Settings.Sha256(a);
                st.Locked = true;
                // 잠금과 동시에 Curtain을 확실히 켭니다.
                st.HideSidebar = true;
                st.HideEndscreen = true;
                st.HidePause = true;
                st.BlockShortsScroll = true;

                DialogResult = DialogResult.OK;
                Close();
            };
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };

            Controls.Add(go);
            Controls.Add(cancel);
            AcceptButton = go;
            CancelButton = cancel;
        }

        private void BuildUnlock()
        {
            Controls.Add(Caption("🔒 잠금 켜짐", 18, 18, 364, MainForm.Danger, FontStyle.Bold, 12f));
            Controls.Add(Caption(
                "지금은 추천 목록이 강제로 차단되고 있습니다. 잠금을 해제하려면 PIN을 입력하세요.",
                18, 48, 364, MainForm.Muted, FontStyle.Regular, 9f));

            Controls.Add(Caption("PIN", 18, 120, 364, MainForm.Muted, FontStyle.Regular, 9f));
            TextBox pin = Pin(18, 142, 364);
            Controls.Add(pin);

            Button go = Action("잠금 해제", 18, 250, 180, MainForm.Brass, MainForm.Ink);
            Button cancel = Action("닫기", 302, 250, 80, MainForm.Stage, MainForm.Paper);

            go.Click += delegate
            {
                string p = pin.Text.Trim();
                if (p.Length == 0) { Warn("PIN을 입력하세요."); return; }
                if (Settings.Sha256(p) != st.PinHash) { Warn("PIN이 올바르지 않습니다."); return; }

                st.Locked = false;
                DialogResult = DialogResult.OK;
                Close();
            };
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };

            Controls.Add(go);
            Controls.Add(cancel);
            AcceptButton = go;
            CancelButton = cancel;
        }

        private void Warn(string text)
        {
            msg.Text = text;
            msg.BringToFront();
        }
    }
}
