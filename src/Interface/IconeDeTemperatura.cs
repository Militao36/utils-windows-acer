using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Ícone com a temperatura, para ficar perto do relógio.
static class IconeDeTemperatura
{
    // Com fundo próprio, para aparecer na barra de tarefas clara e na escura.
    public static Icon Criar(int graus, bool quente)
    {
        var tamanho = SystemInformation.SmallIconSize;
        using var b = new Bitmap(tamanho.Width, tamanho.Height);
        using (var g = Graphics.FromImage(b))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            Tema.Preencher(g, quente ? Tema.Critico : Tema.Azul, new RectangleF(0, 0, b.Width - 0.5f, b.Height - 0.5f), b.Width * 0.18f);
            string texto = graus.ToString();
            using var fonte = new Font("Segoe UI Semibold", b.Height * (texto.Length > 2 ? 0.56f : 0.75f), GraphicsUnit.Pixel);
            using var meio = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip };
            g.DrawString(texto, fonte, Brushes.White, new RectangleF(0, 0, b.Width, b.Height), meio);
        }
        IntPtr h = b.GetHicon();
        try { using var emprestado = Icon.FromHandle(h); return (Icon)emprestado.Clone(); }
        finally { DestroyIcon(h); }
    }

    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
}
