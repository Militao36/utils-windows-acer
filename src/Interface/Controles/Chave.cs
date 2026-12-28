using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// Caixa de marcar desenhada como uma chave de liga e desliga.
class Chave : CheckBox
{
    public Chave()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        AutoSize = false;
        ForeColor = Tema.Tinta;
        BackColor = Tema.Painel;
        Cursor = Cursors.Hand;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float a = Height * 0.7f, l = a * 1.8f, y = (Height - a) / 2, bola = a * 0.7f, folga = (a - bola) / 2;
        var r = new RectangleF(0.5f, y, l, a - 1);
        Tema.Preencher(g, Checked && Enabled ? Tema.Azul : Tema.BotaoSobre, r, (a - 1) / 2);
        if (Focused && ShowFocusCues) Tema.Contornar(g, Tema.Tinta, r, (a - 1) / 2);
        using (var b = new SolidBrush(Checked ? Color.White : Tema.Tinta2))
            g.FillEllipse(b, Checked ? l - bola - folga : folga, y + folga, bola, bola);
        int x = (int)(l + a * 0.5f);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(x, 0, Width - x, Height), Enabled ? Tema.Tinta : Tema.Tinta2,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
    }
}
