// Desenho dos cartões, gráficos, núcleos e da tabela de comparação.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

partial class TelaPrincipal
{
    Point mouse = new(-1, -1);

    static string Nome(uint mhz) { return mhz == 0 ? "Sem limite" : (mhz / 1000.0).ToString("0.0#") + " GHz"; }

    static string NomeNoTexto(uint mhz) { return mhz == 0 ? "sem limite" : Nome(mhz); }

    static string Ghz(double mhz) { return (mhz / 1000).ToString("0.00") + " GHz"; }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var pedido = e.ClipRectangle;
        pedido.Offset(-margem.X, -margem.Y);
        g.TranslateTransform(margem.X, margem.Y);

        if (aba == Nucleos)
        {
            DesenharNucleos(g);
            Comparacao(g);
        }
        if (aba == VisaoGeral && pedido.IntersectsWith(Graficos))
        {
            Grafico(g, new Rectangle(Margem, 188, 608, 220), "Temperatura da CPU", p => p.Temp, 20, 100, 20, "0", " °C", sensor.Erro ?? "Lendo o sensor...");
            Grafico(g, new Rectangle(648, 188, 608, 220), leitor.Hibrido ? "Clock dos P-cores" : "Clock do processador", p => p.Mhz / 1000, 0, 6, 2, "0.00", " GHz", "Sem dados ainda");
        }
        if (Graficos.Contains(pedido)) return; // só o mouse andou no gráfico

        ADireita(g, (ModoJogo.Jogo != null ? $"Em jogo: {ModoJogo.Jogo}  ·  " : "") + bateria, normal, Tema.Tinta2, Largura - Margem, 20);
        if (aba == VisaoGeral) { Cartoes(g); Paineis(g); }
    }

    void Cartoes(Graphics g)
    {
        int temp = sensor.Temperatura;
        maxima = Math.Max(maxima, temp); // pode ter chegado leitura nova desde o último segundo
        bool quente = temp >= 95;
        Cartao(g, 0, "Processador", temp > 0 ? $"{temp} °C" : "—", temp > 0 ? $"{(quente ? "⚠ No limite  ·  " : "")}máxima {maxima} °C" : sensor.Ligado ? "Lendo o sensor..." : "Sem leitura", quente);
        Cartao(g, 1, "Clock", mhzP > 0 ? Ghz(mhzP) : "—", $"{NomeDoLimite()}  ·  uso {usoTotal:0}%");
        Cartao(g, 2, "Placa de vídeo", gpuTemp > 0 ? $"{gpuTemp} °C" : "—", gpuTemp > 0 ? $"{gpuMhz} MHz" : "Sem leitura");
        Cartao(g, 3, "Ventoinha", sensor.VentoinhaCpu > 0 ? $"{sensor.VentoinhaCpu} RPM" : "—", sensor.VentoinhaGpu > 0 ? $"vídeo {sensor.VentoinhaGpu} RPM" : temp > 0 ? "Parada" : "Sem leitura");
    }

    string NomeDoLimite() { return limite == 0 ? "sem limite" : $"limite {Nome(limite)}"; }

    void Paineis(Graphics g)
    {
        int x = Margem;
        Painel(g, x, "Desempenho", "Limite de clock");
        x += Coluna + 16;
        Painel(g, x, "Ventoinha", "Quem controla");
        Escrever(g, SituacaoVentoinha(), normal, Tema.Tinta, new Rectangle(x + 13, TopoPaineis + 122, 370, 60));
        bool fora = Bateria.EmUso();
        if (Modelo.ControlaVentoinha) Escrever(g, $"Subir aos poucos começa de leve em {CurvaVentoinha.Inicio(fora)} °C e só chega ao máximo perto de {(Modelo.Testado ? 100 : 95)} °C.", pequena, Tema.Tinta2, new Rectangle(x + 13, TopoPaineis + 212, 370, 50));
        x += Coluna + 16;
        Painel(g, x, "Energia", "Modo de uso");
        Escrever(g, "Taxa da tela", pequena, Tema.Tinta2, x + 13, TopoPaineis + 122);
    }

    void Painel(Graphics g, int x, string titulo, string legenda)
    {
        Quadro(g, x, TopoPaineis, Coluna, 276);
        Escrever(g, titulo, forte, Tema.Tinta, x + 13, TopoPaineis + 12);
        Escrever(g, legenda, pequena, Tema.Tinta2, x + 13, TopoPaineis + 46);
    }

    string SituacaoVentoinha()
    {
        int temp = sensor.Temperatura;
        if (!Modelo.ControlaVentoinha) return $"O controle ainda não foi liberado para o {Modelo.Nome}. A Acer decide a velocidade.";
        if (!sensor.ControlarVentoinha) return "A Acer decide a velocidade.";
        if (temp == 0) return "Aguardando a temperatura...";
        if (sensor.Velocidade < 0) return "⚠ O notebook recusou o comando. A Acer continua no controle.";
        bool fora = Bateria.EmUso();
        if (sensor.Velocidade == 0) return (fora ? "Na bateria, abaixo de " : "Abaixo de ") + CurvaVentoinha.Inicio(fora) + " °C: a Acer decide a velocidade.";
        if (!Modelo.Testado) return (fora ? "Na bateria, v" : "V") + $"entoinhas em {sensor.Velocidade}%";
        return (fora ? "Na bateria, meta: " : "Meta: ") + CurvaVentoinha.Meta(Math.Max(temp, (int)gpuTemp), fora) + " RPM  ·  em " + sensor.Velocidade + "%";
    }

    void Cartao(Graphics g, int posicao, string titulo, string valor, string detalhe, bool alerta = false)
    {
        int x = Margem + posicao * 312;
        Quadro(g, x, 62, 296, 110);
        if (alerta) Tema.Contornar(g, Tema.Critico, new RectangleF(E(x), E(62), E(296), E(110)), E(8));
        Escrever(g, titulo, pequena, Tema.Tinta2, x + 13, 72);
        Escrever(g, valor, grande, Tema.Tinta, x + 10, 90);
        Escrever(g, detalhe, pequena, Tema.Tinta2, x + 13, 140);
    }

    void DesenharNucleos(Graphics g)
    {
        int p = 0, ec = 0;
        // Cada P-core aparece no Windows como dois processadores: mostra o mais ocupado.
        foreach (var grupo in nucleos.GroupBy(n => n.Fisico))
        {
            var n = grupo.OrderByDescending(q => q.Uso).First();
            int i = n.Desempenho ? p++ : ec++;
            int linha = (n.Desempenho ? 0 : 1) + i / 8;
            int x = Margem + i % 8 * 155, y = 62 + linha * 108;
            Quadro(g, x, y, 147, 98);
            Escrever(g, (!leitor.Hibrido ? "N" : n.Desempenho ? "P" : "E") + (i + 1), pequena, Tema.Tinta2, x + 11, y + 10);
            ADireita(g, $"{n.Uso:0}%", pequena, Tema.Tinta2, x + 137, y + 10);
            Escrever(g, n.Mhz > 0 ? Ghz(n.Mhz) : "Parado", forte, n.Mhz > 0 ? Tema.Tinta : Tema.Tinta2, x + 11, y + 38);
            Barra(g, x + 13, y + 78, 121, Tema.Linha);
            if (n.Uso >= 1) Barra(g, x + 13, y + 78, Math.Max(6, 121 * n.Uso / 100), Tema.Azul);
        }
    }

    void Grafico(Graphics g, Rectangle r, string titulo, Func<Ponto, double> valor, double min, double max, double passo, string formato, string unidade, string vazio)
    {
        Quadro(g, r.X, r.Y, r.Width, r.Height);
        Escrever(g, titulo, forte, Tema.Tinta, r.X + 16, r.Y + 10);
        float esq = E(r.X + 48), dir = E(r.Right - 18), topo = E(r.Y + 48), baixo = E(r.Bottom - 32);
        Func<double, float> py = v => baixo - (float)((Math.Max(min, Math.Min(max, v)) - min) / (max - min)) * (baixo - topo);
        Func<int, float> px = i => dir - (historico.Count - 1 - i) * (dir - esq) / (PontosNoGrafico - 1);

        using (var grade = new Pen(Tema.Linha))
            for (double v = min; v <= max + 0.01; v += passo)
            {
                g.DrawLine(grade, esq, py(v), dir, py(v));
                Escrever(g, v.ToString("0"), pequena, Tema.Tinta2, r.X + 16, (int)(py(v) / escala) - 8);
            }
        Escrever(g, "3 min atrás", pequena, Tema.Tinta2, r.X + 44, r.Bottom - 26);
        Escrever(g, "agora", pequena, Tema.Tinta2, r.Right - 54, r.Bottom - 26);

        if (!historico.Any(p => valor(p) > 0)) { Escrever(g, vazio, normal, Tema.Tinta2, r.X + 60, r.Y + 96); return; }

        // Leitura ausente (0) interrompe a linha em vez de desenhar uma queda falsa.
        using (var caneta = new Pen(Tema.Azul, 2 * escala) { LineJoin = LineJoin.Round })
        {
            var trecho = new List<PointF>();
            for (int i = 0; i <= historico.Count; i++)
            {
                if (i < historico.Count && valor(historico[i]) > 0) { trecho.Add(new PointF(px(i), py(valor(historico[i])))); continue; }
                if (trecho.Count > 1) g.DrawLines(caneta, trecho.ToArray());
                trecho.Clear();
            }
        }

        if (mouse.X < esq || mouse.X > dir || mouse.Y < E(r.Y) || mouse.Y > E(r.Bottom)) return;
        int k = historico.Count - 1 - (int)Math.Round((dir - mouse.X) / ((dir - esq) / (PontosNoGrafico - 1)));
        if (k < 0 || k >= historico.Count || valor(historico[k]) <= 0) return;
        var alvo = historico[k];
        using (var guia = new Pen(Tema.Tinta2)) g.DrawLine(guia, px(k), topo, px(k), baixo);
        using (var cor = new SolidBrush(Tema.Azul)) g.FillEllipse(cor, px(k) - E(4), py(valor(alvo)) - E(4), E(8), E(8));
        string texto = $"{valor(alvo).ToString(formato)}{unidade}  ·  {historico.Count - 1 - k} s atrás  ·  {NomeNoTexto(alvo.Limite)}";
        ADireita(g, texto, pequena, Tema.Tinta, r.Right - 14, r.Y + 13);
    }

    void Comparacao(Graphics g)
    {
        Quadro(g, Margem, 396, 1232, 304);
        Escrever(g, "Comparação dos limites testados", forte, Tema.Tinta, 40, 412);
        Escrever(g, $"Só conta com uso total acima de {UsoMinimo}%", pequena, Tema.Tinta2, 300, 416);
        int[] col = [40, 220, 390, 560, 730, 900, 1070];
        string[] titulos = ["Limite", "Tempo medido", "Clock médio", "Clock máximo", "Temp. média", "Temp. máxima", "Uso médio"];
        for (int i = 0; i < col.Length; i++) Escrever(g, titulos[i], pequena, Tema.Tinta2, col[i], 458);
        if (resultados.Count == 0)
        {
            Escrever(g, "Abra um jogo ou render, use alguns minutos em cada limite e compare aqui.", normal, Tema.Tinta2, 40, 494);
            return;
        }
        // Cabem 5 linhas: mostra o limite atual e os outros com mais tempo medido.
        var linhas = resultados.OrderByDescending(r => r.Key == limite).ThenByDescending(r => r.Value.Segundos).Take(5)
            .OrderByDescending(r => r.Key == 0 ? uint.MaxValue : r.Key);
        int y = 488;
        foreach (var l in linhas)
        {
            var r = l.Value;
            Color cor = l.Key == limite ? Tema.Tinta : Tema.Tinta2;
            string[] v = [Nome(l.Key) + (l.Key == limite ? " (atual)" : ""), $"{r.Segundos / 60} min {r.Segundos % 60} s", Ghz(r.Mhz), Ghz(Pico(l.Key)),
                r.SegundosTemp > 0 ? $"{r.Temp:0} °C" : "—", r.SegundosTemp > 0 ? $"{r.Maxima:0} °C" : "—", $"{r.Uso:0}%"];
            for (int i = 0; i < col.Length; i++) Escrever(g, v[i], normal, cor, col[i], y);
            y += 38;
        }
    }

    void Quadro(Graphics g, int x, int y, int l, int a)
    {
        Tema.Preencher(g, Tema.Painel, new RectangleF(E(x), E(y), E(l), E(a)), E(8));
    }

    void Barra(Graphics g, double x, double y, double l, Color cor)
    {
        Tema.Preencher(g, cor, new RectangleF(E(x), E(y), E(l), E(5)), E(5) / 2f);
    }

    void Escrever(Graphics g, string t, Font f, Color cor, int x, int y)
    {
        using var b = new SolidBrush(cor);
        g.DrawString(t, f, b, E(x), E(y));
    }

    void Escrever(Graphics g, string t, Font f, Color cor, Rectangle r) // quebra linhas
    {
        using var b = new SolidBrush(cor);
        g.DrawString(t, f, b, Area(r.X, r.Y, r.Width, r.Height));
    }

    void ADireita(Graphics g, string t, Font f, Color cor, int direita, int y)
    {
        Escrever(g, t, f, cor, direita - (int)(g.MeasureString(t, f).Width / escala), y);
    }

    Rectangle Area(int x, int y, int l, int a) { return new Rectangle(E(x), E(y), E(l), E(a)); }
    Rectangle Graficos { get { return Area(Margem, 186, 1232, 224); } }

    // O mouse só muda os gráficos, então só eles são redesenhados.
    void MoverMouse(Point p)
    {
        p.Offset(-margem.X, -margem.Y);
        bool dentro = aba == VisaoGeral && (Graficos.Contains(p) || Graficos.Contains(mouse));
        mouse = p;
        if (!dentro) return;
        var area = Graficos;
        area.Offset(margem);
        Invalidate(area);
    }

    protected override void OnMouseMove(MouseEventArgs e) { MoverMouse(e.Location); base.OnMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e) { MoverMouse(new Point(-1, -1)); base.OnMouseLeave(e); }
}
