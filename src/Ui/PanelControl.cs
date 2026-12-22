using System;
using System.Drawing;
using System.Windows.Forms;
using BarMonitor.App;

namespace BarMonitor.Ui
{
    /// <summary>Base of the owner-drawn panel controls: double buffering, hover tracking and safe painting.</summary>
    public abstract class PanelControl : Control
    {
        protected readonly Theme Theme;

        protected PanelControl(Theme theme)
        {
            if (theme == null) throw new ArgumentNullException("theme");
            Theme = theme;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.StandardDoubleClick | ControlStyles.Selectable, false);
            TabStop = false;
            BackColor = Theme.Background;
        }

        /// <summary>Draws the control; the background is already filled.</summary>
        protected abstract void Draw(Graphics g);

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // OnPaint covers every pixel.
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            try
            {
                Theme.Fill(e.Graphics, ClientRectangle, Theme.Background);
                Theme.HighQuality(e.Graphics);
                Draw(e.Graphics);
            }
            catch (Exception ex)
            {
                Log.Error(GetType().Name + " paint failed", ex);
            }
        }
    }
}
