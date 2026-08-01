using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace YoutubeMask
{
    /// <summary>
    /// 시청 시간이 끝났을 때 덮는 하얀 화면(전체 Curtain).
    ///
    ///  Full = true  : 창 전체를 덮습니다. (오늘 1시간 30분을 다 쓴 경우)
    ///  Full = false : 위 막대는 남겨 둡니다. (시간을 더하면 이어서 볼 수 있는 경우)
    /// </summary>
    public class BlockScreen : Panel
    {
        private static readonly Color TextInk = ColorTranslator.FromHtml("#2A2226");
        private static readonly Color TextSoft = ColorTranslator.FromHtml("#7A6E72");
        private static readonly Color Accent = ColorTranslator.FromHtml("#B07A1E");
        private static readonly Color Moon = ColorTranslator.FromHtml("#F6D998");
        private static readonly Color Green = ColorTranslator.FromHtml("#2E9E63");

        public bool Full = true;
        public string Headline = "";
        public string DateLine = "";
        public string WaitLine = "";
        public string CheerLine = "건강한 도파민을 지켜주세요";

        public BlockScreen()
        {
            BackColor = Color.White;
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            int w = ClientSize.Width;
            int h = ClientSize.Height;
            if (w < 40 || h < 40) return;

            // 화면이 작아지면 글자도 조금 줄입니다.
            float scale = Math.Min(1f, Math.Min(w / 720f, h / 460f));
            if (scale < 0.62f) scale = 0.62f;

            using (Font fHead = new Font("Malgun Gothic", 21f * scale, FontStyle.Bold))
            using (Font fDate = new Font("Malgun Gothic", 14f * scale, FontStyle.Bold))
            using (Font fWait = new Font("Malgun Gothic", 12.5f * scale))
            using (Font fCheer = new Font("Malgun Gothic", 12.5f * scale, FontStyle.Bold))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Near;

                int moonSize = (int)(96 * scale);
                int gapAfterMoon = (int)(34 * scale);
                int gap = (int)(14 * scale);

                float headH = g.MeasureString(Headline, fHead, w, sf).Height;
                float dateH = g.MeasureString(DateLine, fDate, w, sf).Height;
                float waitH = g.MeasureString(WaitLine, fWait, w, sf).Height;
                float cheerH = g.MeasureString(CheerLine, fCheer, w, sf).Height;

                float total = moonSize + gapAfterMoon + headH + gap + dateH
                              + (int)(6 * scale) + waitH + (int)(26 * scale) + cheerH;

                float y = (h - total) / 2f;
                if (y < 20) y = 20;

                DrawMoon(g, (w - moonSize) / 2f, y, moonSize);
                y += moonSize + gapAfterMoon;

                using (SolidBrush b = new SolidBrush(TextInk))
                {
                    g.DrawString(Headline, fHead, b, new RectangleF(0, y, w, headH + 4), sf);
                }
                y += headH + gap;

                using (SolidBrush b = new SolidBrush(Accent))
                {
                    g.DrawString(DateLine, fDate, b, new RectangleF(0, y, w, dateH + 4), sf);
                }
                y += dateH + (int)(6 * scale);

                using (SolidBrush b = new SolidBrush(TextSoft))
                {
                    g.DrawString(WaitLine, fWait, b, new RectangleF(0, y, w, waitH + 4), sf);
                }
                y += waitH + (int)(26 * scale);

                // 응원 문구 — 연한 초록 알약 배경 위에
                float cheerW = g.MeasureString(CheerLine, fCheer).Width + 34 * scale;
                float cheerX = (w - cheerW) / 2f;
                using (GraphicsPath pill = RoundedRect(cheerX, y - 7 * scale, cheerW, cheerH + 14 * scale, (cheerH + 14 * scale) / 2f))
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(28, Green)))
                {
                    g.FillPath(bg, pill);
                }
                using (SolidBrush b = new SolidBrush(Green))
                {
                    g.DrawString(CheerLine, fCheer, b, new RectangleF(0, y, w, cheerH + 4), sf);
                }
            }
        }

        /// <summary>초승달 — 큰 원에서 살짝 겹친 원을 배경색으로 덜어냅니다.</summary>
        private void DrawMoon(Graphics g, float x, float y, float size)
        {
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddEllipse(x, y, size, size);
                using (SolidBrush b = new SolidBrush(Moon))
                {
                    g.FillPath(b, path);
                }
            }
            using (SolidBrush cut = new SolidBrush(BackColor))
            {
                g.FillEllipse(cut, x + size * 0.26f, y - size * 0.10f, size, size);
            }
        }

        private static GraphicsPath RoundedRect(float x, float y, float w, float h, float r)
        {
            GraphicsPath p = new GraphicsPath();
            if (r * 2 > h) r = h / 2f;
            if (r * 2 > w) r = w / 2f;

            p.AddArc(x, y, r * 2, r * 2, 180, 90);
            p.AddArc(x + w - r * 2, y, r * 2, r * 2, 270, 90);
            p.AddArc(x + w - r * 2, y + h - r * 2, r * 2, r * 2, 0, 90);
            p.AddArc(x, y + h - r * 2, r * 2, r * 2, 90, 90);
            p.CloseFigure();
            return p;
        }
    }
}
