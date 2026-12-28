using System.Drawing;
using System.Drawing.Drawing2D;

// Cores e formas usadas em toda a interface.
static class Tema
{
    public static readonly Color Fundo = Color.FromArgb(0x10, 0x10, 0x10), Painel = Color.FromArgb(0x1A, 0x1A, 0x1A),
        Botao = Color.FromArgb(0x2A, 0x2A, 0x2A), BotaoSobre = Color.FromArgb(0x38, 0x38, 0x38), Linha = Color.FromArgb(0x30, 0x30, 0x30),
        Tinta = Color.FromArgb(0xEF, 0xEF, 0xEF), Tinta2 = Color.FromArgb(0x9C, 0x9C, 0x9C),
        Azul = Color.FromArgb(0x39, 0x87, 0xE5), Critico = Color.FromArgb(0xDC, 0x3C, 0x3D);

    public static void Preencher(Graphics g, Color cor, RectangleF r, float raio)
    {
        using var forma = Arredondado(r, raio);
        using var b = new SolidBrush(cor);
        g.FillPath(b, forma);
    }

    public static void Contornar(Graphics g, Color cor, RectangleF r, float raio)
    {
        using var forma = Arredondado(r, raio);
        using var c = new Pen(cor);
        g.DrawPath(c, forma);
    }

    static GraphicsPath Arredondado(RectangleF r, float raio)
    {
        float d = raio * 2;
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}
