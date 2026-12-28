using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// Campo "−  4000 MHz  +". Também aceita as setas do teclado e a roda do mouse.
class SeletorMhz : Control
{
    public const int Minimo = 1000, Maximo = 5800;
    const int Passo = 100;
    int valor;
    public event EventHandler Mudou;

    public SeletorMhz(uint inicial)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        SetStyle(ControlStyles.StandardDoubleClick, false); // cliques rápidos contam todos
        BackColor = Tema.Painel;
        Cursor = Cursors.Hand;
        TabStop = true;
        valor = Limitar((int)inicial);
    }

    public uint Valor { get { return (uint)valor; } }

    static int Limitar(int v) { return Math.Max(Minimo, Math.Min(Maximo, v)); }

    void Somar(int mhz)
    {
        int novo = Limitar(valor + mhz);
        if (novo == valor) return;
        valor = novo;
        Invalidate();
        Mudou?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (e.Button != MouseButtons.Left) return;
        if (e.X < Height) Somar(-Passo);
        else if (e.X > Width - Height) Somar(Passo);
    }

    protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Somar(Math.Sign(e.Delta) * Passo); }

    protected override bool IsInputKey(Keys k) { return k == Keys.Up || k == Keys.Down || k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Right) Somar(Passo);
        if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Left) Somar(-Passo);
    }

    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Tema.Preencher(g, Tema.Botao, r, Height * 0.2f);
        if (Focused && ShowFocusCues) Tema.Contornar(g, Tema.Tinta, r, Height * 0.2f);
        const TextFormatFlags Meio = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
        TextRenderer.DrawText(g, "−", Font, new Rectangle(0, 0, Height, Height), Tema.Tinta2, Meio);
        TextRenderer.DrawText(g, $"{valor} MHz", Font, new Rectangle(Height, 0, Width - 2 * Height, Height), Tema.Tinta, Meio);
        TextRenderer.DrawText(g, "+", Font, new Rectangle(Width - Height, 0, Height, Height), Tema.Tinta2, Meio);
    }
}
