using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DouyinSwitch
{
    static class SwitchStyle
    {
        public static readonly Color Canvas = Color.FromArgb(16, 17, 22);
        public static readonly Color Rail = Color.FromArgb(12, 13, 17);
        public static readonly Color Surface = Color.FromArgb(26, 28, 36);
        public static readonly Color Field = Color.FromArgb(20, 22, 29);
        public static readonly Color Ink = Color.FromArgb(247, 248, 252);
        public static readonly Color Muted = Color.FromArgb(170, 174, 191);
        public static readonly Color Line = Color.FromArgb(53, 57, 70);
        public static readonly Color Accent = Color.FromArgb(255, 98, 130);
        public static readonly Color Primary = Color.FromArgb(204, 23, 72);
        public static readonly Color PrimaryHover = Color.FromArgb(218, 21, 72);
        public static readonly Color PrimaryPressed = Color.FromArgb(178, 15, 62);
        public static readonly Color Tint = Color.FromArgb(51, 30, 47);
        public static readonly Color Raised = Color.FromArgb(36, 39, 51);
        public static readonly Color Hover = Color.FromArgb(47, 50, 64);
        public static readonly Color Focus = Color.FromArgb(107, 237, 230);
        public static readonly Color SuccessSurface = Color.FromArgb(23, 49, 52);
        public static readonly Color Warning = Color.FromArgb(253, 207, 128);
        public static readonly Color WarningSurface = Color.FromArgb(54, 43, 30);

        public static void Form(Form form, Size contentSize, bool dialog)
        {
            form.Font = new Font("Microsoft YaHei UI", 10);
            form.AutoScaleMode = AutoScaleMode.Dpi;
            form.ClientSize = contentSize;
            form.BackColor = Canvas;
            form.ForeColor = Ink;
            form.FormBorderStyle = FormBorderStyle.FixedDialog;
            form.StartPosition = dialog ? FormStartPosition.CenterParent : FormStartPosition.CenterScreen;
            form.MaximizeBox = false;
            if (dialog) form.MinimizeBox = false;
        }

        public static Label Label(Control parent, string text, Rectangle bounds, float size = 10, bool bold = false, bool muted = false)
        {
            var label = new Label { Text = text, Font = new Font(parent.Font.FontFamily, size, bold ? FontStyle.Bold : FontStyle.Regular),
                ForeColor = muted ? Muted : Ink, BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft };
            Place(parent, label, bounds);
            return label;
        }

        public static void Place(Control parent, Control child, Rectangle bounds)
        {
            child.Bounds = bounds;
            parent.Controls.Add(child);
        }

        public static void Input(Control field)
        {
            field.BackColor = Field;
            field.ForeColor = Ink;
            var text = field as TextBox;
            if (text != null) text.BorderStyle = BorderStyle.FixedSingle;
            var combo = field as ComboBox;
            if (combo != null) {
                combo.FlatStyle = FlatStyle.Flat;
                combo.DrawMode = DrawMode.OwnerDrawFixed;
                combo.ItemHeight = 25;
                combo.DrawItem += (sender, args) => {
                    var selectedItem = (args.State & DrawItemState.Selected) != 0;
                    using (var brush = new SolidBrush(selectedItem ? Tint : Field)) args.Graphics.FillRectangle(brush, args.Bounds);
                    var textValue = args.Index >= 0 ? combo.GetItemText(combo.Items[args.Index]) : combo.Text;
                    TextRenderer.DrawText(args.Graphics, textValue, combo.Font, args.Bounds, Ink, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                    if ((args.State & DrawItemState.Focus) != 0) args.DrawFocusRectangle();
                };
            }
        }

        public static void PaintBackdrop(Control control, Graphics graphics)
        {
            // Paint the parent beneath the antialiased corners before drawing the control.
            var surface = control.Parent;
            while (surface != null && surface.BackColor.A != 255) surface = surface.Parent;
            using (var fill = new SolidBrush(surface == null ? Canvas : surface.BackColor))
                graphics.FillRectangle(fill, control.ClientRectangle);
            var card = control.Parent as SwitchCard;
            if (card == null) return;
            var state = graphics.Save();
            graphics.SetClip(control.ClientRectangle, CombineMode.Intersect);
            graphics.TranslateTransform(-control.Left, -control.Top);
            card.PaintSurface(graphics);
            graphics.Restore(state);
        }

        public static GraphicsPath Round(Rectangle rectangle, int radius)
        {
            var path = new GraphicsPath();
            var arc = new Rectangle(rectangle.X, rectangle.Y, radius * 2, radius * 2);
            path.AddArc(arc, 180, 90);
            arc.X = rectangle.Right - arc.Width;
            path.AddArc(arc, 270, 90);
            arc.Y = rectangle.Bottom - arc.Height;
            path.AddArc(arc, 0, 90);
            arc.X = rectangle.X;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    // Keep the native list, keyboard handling and accessibility of ComboBox.
    // Paint the closed field like the adjacent buttons on the dark workspace.
    sealed class SwitchDropDown : ComboBox
    {
        public SwitchDropDown()
        {
            DropDownStyle = ComboBoxStyle.DropDownList;
            if (!SystemInformation.HighContrast)
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnSelectedIndexChanged(EventArgs e) { base.OnSelectedIndexChanged(e); Invalidate(); }
        protected override void OnDropDown(EventArgs e) { base.OnDropDown(e); Invalidate(); }
        protected override void OnDropDownClosed(EventArgs e) { base.OnDropDownClosed(e); Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 28 || Height < 18) return;
            var g = e.Graphics;
            SwitchStyle.PaintBackdrop(this, g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var ink = Enabled ? SwitchStyle.Ink : SwitchStyle.Muted;
            using (var shape = SwitchStyle.Round(new Rectangle(0,0,Width-1,Height-1),7))
            using (var brush = new SolidBrush(SwitchStyle.Field))
            using (var edge = new Pen(Focused ? SwitchStyle.Focus : SwitchStyle.Line, Focused ? 2 : 1)) {
                g.FillPath(brush, shape);
                g.DrawPath(edge, shape);
            }
            TextRenderer.DrawText(g, GetItemText(SelectedItem), Font, new Rectangle(9,0,Width-33,Height), ink,
                TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            int x=Width-16, y=Height/2;
            using(var pen=new Pen(SwitchStyle.Muted,1.6f))
                g.DrawLines(pen,new[]{new Point(x-4,y-2),new Point(x,y+2),new Point(x+4,y-2)});
        }
    }

    sealed class SwitchTextBox : TextBox
    {
        public SwitchTextBox()
        {
            AutoSize = false;
            Multiline = true;
            AcceptsReturn = false;
            BorderStyle = BorderStyle.None;
        }
        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            if (e.KeyChar == '\r' || e.KeyChar == '\n') { e.Handled = true; return; }
            base.OnKeyPress(e);
        }
    }

    sealed class InputFrame : Panel
    {
        readonly TextBox editor;
        public InputFrame(TextBox editor)
        {
            this.editor = editor;
            BackColor = SwitchStyle.Field;
            ForeColor = SwitchStyle.Ink;
            DoubleBuffered = true;
            editor.BorderStyle = BorderStyle.None;
            editor.BackColor = SwitchStyle.Field;
            editor.ForeColor = SwitchStyle.Ink;
            editor.GotFocus += (s, e) => Invalidate();
            editor.LostFocus += (s, e) => Invalidate();
            Controls.Add(editor);
            Padding = new Padding(11, 9, 11, 8);
            editor.Dock = DockStyle.Fill;
            TabStop = false;
            Click += (s, e) => editor.Focus();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            SwitchStyle.PaintBackdrop(this, e.Graphics);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var shape = SwitchStyle.Round(new Rectangle(0, 0, Width - 1, Height - 1), 7))
            using (var fill = new SolidBrush(SwitchStyle.Field))
            using (var pen = new Pen(editor.Focused ? SwitchStyle.Focus : SwitchStyle.Line, editor.Focused ? 2 : 1)) {
                e.Graphics.FillPath(fill, shape);
                e.Graphics.DrawPath(pen, shape);
            }
            base.OnPaint(e);
        }
    }

    sealed class SwitchCard : Panel
    {
        readonly Color first;
        readonly Color second;
        public SwitchCard()
            : this(SwitchStyle.Surface, SwitchStyle.Surface) { }

        public SwitchCard(Color first, Color second)
        {
            this.first = first;
            this.second = second;
            BackColor = Color.Transparent;
            DoubleBuffered = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            PaintSurface(e.Graphics);
        }

        internal void PaintSurface(Graphics graphics)
        {
            if (Width < 3 || Height < 3) return;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var shape = SwitchStyle.Round(new Rectangle(0, 0, Width - 1, Height - 1), 18))
            using (var fill = new LinearGradientBrush(ClientRectangle, first, second, 28f))
            using (var edge = new Pen(SwitchStyle.Line))
            {
                graphics.FillPath(fill, shape);
                graphics.DrawPath(edge, shape);
            }
        }
    }

    sealed class SwitchButton : Button
    {
        readonly bool primary;
        bool selected;
        public bool Selected { get { return selected; } set { selected = value; Invalidate(); } }
        public bool IsNavigation { get; set; }
        bool hovered;
        bool pressed;

        public SwitchButton(string text, bool primary = false)
        {
            this.primary = primary;
            Text = text;
            Cursor = Cursors.Hand;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);
            SetStyle(ControlStyles.ResizeRedraw, true);
        }

        int CornerRadius { get { return System.Math.Min(10, System.Math.Min(Width, Height) / 2); } }

        protected override void OnMouseEnter(System.EventArgs e) { base.OnMouseEnter(e); hovered = true; Invalidate(); }
        protected override void OnMouseLeave(System.EventArgs e) { base.OnMouseLeave(e); hovered = pressed = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); pressed = e.Button == MouseButtons.Left; Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); pressed = false; Invalidate(); }
        protected override void OnGotFocus(System.EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(System.EventArgs e) { base.OnLostFocus(e); pressed = false; Invalidate(); }
        protected override void OnEnabledChanged(System.EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            SwitchStyle.PaintBackdrop(this, e.Graphics);
            if (Width < 6 || Height < 6) return;
            var fill = primary ? SwitchStyle.Primary : selected ? SwitchStyle.Tint : IsNavigation ? SwitchStyle.Rail : SwitchStyle.Raised;
            var ink = selected ? SwitchStyle.Accent : IsNavigation ? SwitchStyle.Muted : SwitchStyle.Ink;
            if (Enabled && hovered) fill = primary ? SwitchStyle.PrimaryHover : SwitchStyle.Hover;
            if (Enabled && pressed) fill = primary ? SwitchStyle.PrimaryPressed : SwitchStyle.Raised;
            if (!Enabled) {
                fill = SwitchStyle.Field;
                ink = SwitchStyle.Muted;
            }
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var outline = SwitchStyle.Round(ClientRectangle, CornerRadius))
            using (var brush = new SolidBrush(fill))
                e.Graphics.FillPath(brush, outline);
            if ((!IsNavigation && !primary) || !Enabled)
            using (var border = SwitchStyle.Round(new Rectangle(1, 1, Width - 2, Height - 2), System.Math.Max(1, CornerRadius - 1)))
            using (var pen = new Pen(SwitchStyle.Line))
                e.Graphics.DrawPath(pen, border);
            if (Focused && ShowFocusCues)
            using (var ring = SwitchStyle.Round(new Rectangle(3, 3, Width - 6, Height - 6), System.Math.Max(1, CornerRadius - 3)))
            using (var pen = new Pen(primary && Enabled ? SwitchStyle.Ink : SwitchStyle.Focus, 2))
                e.Graphics.DrawPath(pen, ring);
            var bounds = IsNavigation ? new Rectangle(19, 0, Width - 26, Height) : ClientRectangle;
            if (IsNavigation && selected)
                using (var mark = new SolidBrush(SwitchStyle.Accent))
                    e.Graphics.FillRectangle(mark, 7, (Height - 16) / 2, 3, 16);
            var alignment = IsNavigation ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter;
            TextRenderer.DrawText(e.Graphics, Text, Font, bounds, ink, alignment |
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }
}
