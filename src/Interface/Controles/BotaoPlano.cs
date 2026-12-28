using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// Botão arredondado. Marcado = a opção em uso.
class BotaoPlano : Button
{
    bool marcado, sobre;

    public BotaoPlano()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        ForeColor = Tema.Tinta;
        BackColor = Tema.Painel;
        Cursor = Cursors.Hand;
    }

    public bool Marcado
    {
        get { return marcado; }
        set { if (marcado != value) { marcado = value; Invalidate(); } }
    }

    protected override void OnMouseEnter(EventArgs e) { sobre = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { sobre = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        float raio = Height * 0.2f;
        Tema.Preencher(g, marcado ? Tema.Azul : sobre ? Tema.BotaoSobre : Tema.Botao, r, raio);
        if (Focused && ShowFocusCues) Tema.Contornar(g, Tema.Tinta, r, raio);
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, marcado ? Color.White : Enabled ? Tema.Tinta : Tema.Tinta2,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }
}
