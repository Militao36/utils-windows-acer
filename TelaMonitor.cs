// Tela com clock por núcleo, temperatura, histórico e ajuste do limite de clock.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

class TelaMonitor : Form
{
    class Ponto { public double Mhz, Temp; public uint Limite; }

    // Médias de cada limite testado, só com o processador trabalhando.
    class Resultado { public int Segundos, SegundosTemp; public double Mhz, Uso, Temp, Maxima; }

    const int PontosNoGrafico = 180; // 1 por segundo
    const double UsoMinimo = 15;     // abaixo disso não entra na comparação
    const int EsperaAposTroca = 5;   // segundos ignorados depois de mudar o limite

    static readonly Color Fundo = Color.FromArgb(0x10, 0x10, 0x10), Painel = Color.FromArgb(0x19, 0x19, 0x19),
        Linha = Color.FromArgb(0x38, 0x38, 0x38), Tinta = Color.FromArgb(0xEF, 0xEF, 0xEF),
        Tinta2 = Color.FromArgb(0x9C, 0x9C, 0x9C), Azul = Color.FromArgb(0x39, 0x87, 0xE5),
        Critico = Color.FromArgb(0xDC, 0x3C, 0x3D);

    readonly LeitorDeClock leitor = new LeitorDeClock();
    readonly SensorAcer sensor = new SensorAcer();
    List<Nucleo> nucleos = new List<Nucleo>(); // cópia da última leitura, só usada pela janela
    volatile bool encerrar;
    readonly List<Ponto> historico = new List<Ponto>();
    readonly SortedDictionary<uint, Resultado> resultados = new SortedDictionary<uint, Resultado>();
    readonly Dictionary<uint, double> picos = new Dictionary<uint, double>(); // maior clock visto em cada limite
    readonly Dictionary<uint, Button> botoes = new Dictionary<uint, Button>();
    // Tudo é desenhado numa folha de Largura x Altura, ampliada para caber na janela.
    const int Largura = 940, Altura = 866;
    readonly Dictionary<Control, Rectangle> lugares = new Dictionary<Control, Rectangle>();
    readonly HashSet<Control> letraNormal = new HashSet<Control>();
    Font pequena, normal, forte, grande;
    float escala;
    Point margem;
    readonly Button ligarSensor, limpar, normalModo, economia, hzMenor, hzMaior, ventoAcer, ventoCurva;
    readonly NumericUpDown outro, mhzJogo;
    readonly ToolTip dica = new ToolTip();

    uint limite;
    volatile uint gpuTemp, gpuMhz;
    double mhzP, mhzE, usoTotal;
    int maxima, desdeTroca, hz, menorHz, maiorHz;
    bool preferirE;
    string tela, bateria = "";
    Point mouse = new Point(-1, -1);

    public TelaMonitor(Icon icone)
    {
        using (var g = CreateGraphics()) escala = g.DpiX / 96f;
        CriarFontes();
        Text = "Utils Windows Acer";
        Icon = icone;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Fundo;
        ForeColor = Tinta;
        Font = normal;
        DoubleBuffered = true;
        ResizeRedraw = true;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(E(Largura), E(Altura));
        MinimumSize = new Size(700, 660);

        limite = LimiteDeClock.Ler();

        ligarSensor = Botao("Ligar temperatura", 388, 58, 138, delegate { sensor.Ligar(); AtualizarBotoes(); });

        int x = 16;
        foreach (uint mhz in new uint[] { 0, 4500, 4200, 4000, 3800, 3500, 3000 })
        {
            uint valor = mhz;
            int largura = mhz == 0 ? 96 : 76;
            botoes[mhz] = Botao(Nome(mhz), x, 690, largura, delegate { Aplicar(valor); });
            x += largura + 6;
        }
        outro = CampoMhz(x + 14, 692, limite >= 1000 && limite <= 5800 ? limite : 4000);
        Botao("Aplicar MHz", x + 96, 690, 100, delegate { Aplicar((uint)outro.Value); });
        limpar = Botao("Zerar", 852, 514, 60, delegate { resultados.Clear(); picos.Clear(); maxima = 0; Invalidate(); });

        var emJogo = Caixa("Em jogos, usar", 440, 662, ModoJogo.Ligado);
        emJogo.CheckedChanged += delegate { ModoJogo.Ligado = emJogo.Checked; };
        dica.SetToolTip(emJogo, "Troca o limite quando um jogo abre e volta ao anterior quando ele fecha. Só na tomada.");
        mhzJogo = CampoMhz(572, 659, ModoJogo.Mhz);
        mhzJogo.ValueChanged += delegate { ModoJogo.Mhz = (uint)mhzJogo.Value; };

        normalModo = Botao("Normal", 16, 756, 96, delegate { Modo(false); });
        economia = Botao("Economia", 118, 756, 96, delegate { Modo(true); });
        dica.SetToolTip(normalModo, "Tela na taxa máxima. O Windows escolhe os núcleos.");
        dica.SetToolTip(economia, "Tela a 60 Hz. Na bateria, o Windows prefere os E-cores.");
        hzMenor = Botao("", 250, 756, 76, delegate { Tentar(() => TaxaDaTela.Definir(tela, menorHz)); });
        hzMaior = Botao("", 332, 756, 76, delegate { Tentar(() => TaxaDaTela.Definir(tela, maiorHz)); });

        var automatica = Caixa("Economia automática ao tirar da tomada", 440, 728, EconomiaAutomatica.Ligada);
        automatica.CheckedChanged += delegate { EconomiaAutomatica.Ligada = automatica.Checked; };

        ventoAcer = Botao("Automática (Acer)", 16, 822, 140, delegate
        {
            sensor.ControlarVentoinha = false;
            Preferencias.Gravar("Ventoinha", 0);
            AtualizarBotoes();
        });
        ventoCurva = Botao("Subir com a temperatura", 162, 822, 180, delegate
        {
            sensor.Ligar();
            sensor.ControlarVentoinha = true;
            Preferencias.Gravar("Ventoinha", 1);
            AtualizarBotoes();
        });
        dica.SetToolTip(ventoCurva, "Acelera aos poucos a partir de " + CurvaVentoinha.Inicio(false) + " °C. Na bateria é mais silencioso: só a partir de " + CurvaVentoinha.Inicio(true) + " °C. Continua valendo com esta tela fechada.");

        LerEconomia();
        ActiveControl = botoes[limite == 0 || !botoes.ContainsKey(limite) ? 0 : limite];
        AtualizarBotoes();
        WindowState = FormWindowState.Maximized;
        Ajustar();
    }

    // Tamanhos em pixels, para acompanhar a escala da folha.
    void CriarFontes()
    {
        Func<string, float, Font> f = (nome, pontos) => new Font(nome, pontos * 96 / 72 * escala, GraphicsUnit.Pixel);
        pequena = f("Segoe UI", 8.5f);
        normal = f("Segoe UI", 9.5f);
        forte = f("Segoe UI Semibold", 10f);
        grande = f("Segoe UI Semibold", 17f);
    }

    protected override void OnClientSizeChanged(EventArgs e)
    {
        base.OnClientSizeChanged(e);
        Ajustar();
    }

    // Amplia a folha até o tamanho da janela e a centraliza.
    void Ajustar()
    {
        if (normal == null || WindowState == FormWindowState.Minimized || ClientSize.Width == 0) return;
        float nova = Math.Min(ClientSize.Width / (float)Largura, ClientSize.Height / (float)Altura);
        SuspendLayout();
        if (Math.Abs(nova - escala) > 0.001f)
        {
            escala = nova;
            var velhas = new[] { pequena, normal, forte, grande };
            CriarFontes();
            Font = normal;
            foreach (Control c in lugares.Keys) c.Font = letraNormal.Contains(c) ? normal : pequena;
            foreach (var f in velhas) f.Dispose();
        }
        margem = new Point((ClientSize.Width - E(Largura)) / 2, (ClientSize.Height - E(Altura)) / 2);
        foreach (var l in lugares) Posicionar(l.Key, l.Value);
        ResumeLayout();
        Invalidate();
    }

    void Posicionar(Control c, Rectangle r)
    {
        c.Location = new Point(margem.X + E(r.X), margem.Y + E(r.Y));
        if (r.Width > 0) c.Size = new Size(E(r.Width), E(r.Height)); // 0 = tamanho automático
    }

    void Colocar(Control c, Rectangle r, bool comLetraNormal)
    {
        lugares[c] = r;
        if (comLetraNormal) letraNormal.Add(c);
        c.Font = comLetraNormal ? normal : pequena;
        Posicionar(c, r);
        Controls.Add(c);
    }

    CheckBox Caixa(string texto, int x, int y, bool marcada)
    {
        var c = new CheckBox { Text = texto, Checked = marcada, ForeColor = Tinta, AutoSize = true };
        Colocar(c, new Rectangle(x, y, 0, 0), true);
        return c;
    }

    NumericUpDown CampoMhz(int x, int y, uint valor)
    {
        var c = new NumericUpDown { Minimum = 1000, Maximum = 5800, Increment = 100, BackColor = Painel, ForeColor = Tinta, BorderStyle = BorderStyle.FixedSingle };
        c.Value = Math.Max(1000, Math.Min(5800, valor));
        Colocar(c, new Rectangle(x, y, 76, 28), true);
        return c;
    }

    int E(double v) { return (int)Math.Round(v * escala); }

    static string Nome(uint mhz) { return mhz == 0 ? "Sem limite" : (mhz / 1000.0).ToString("0.0#") + " GHz"; }

    static string NomeNoTexto(uint mhz) { return mhz == 0 ? "sem limite" : Nome(mhz); }

    static string Ghz(double mhz) { return (mhz / 1000).ToString("0.00") + " GHz"; }

    Button Botao(string texto, int x, int y, int largura, EventHandler clique)
    {
        var b = new Button { Text = texto, FlatStyle = FlatStyle.Flat, BackColor = Painel, ForeColor = Tinta };
        b.FlatAppearance.BorderColor = Linha;
        b.Click += clique;
        Colocar(b, new Rectangle(x, y, largura, 30), false);
        return b;
    }

    void Aplicar(uint mhz)
    {
        try
        {
            LimiteDeClock.Definir(mhz);
            limite = LimiteDeClock.Ler();
            desdeTroca = 0;
        }
        catch (Exception e) { MessageBox.Show(this, e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
        AtualizarBotoes();
        Invalidate();
    }

    void Modo(bool economizar)
    {
        Tentar(() =>
        {
            EconomiaAutomatica.EsquecerTroca(); // escolha manual: a troca automática não desfaz
            PreferenciaECores.Definir(economizar);
            TaxaDaTela.Definir(tela, economizar ? menorHz : maiorHz);
        });
    }

    void Tentar(Action acao)
    {
        try { acao(); }
        catch (Exception e) { MessageBox.Show(this, e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
        LerEconomia();
        AtualizarBotoes();
        Invalidate();
    }

    // Lê o estado real: a taxa e a política também podem mudar fora daqui.
    void LerEconomia()
    {
        string onde = Screen.FromControl(this).DeviceName;
        if (onde != tela)
        {
            tela = onde;
            maiorHz = TaxaDaTela.Maior(tela);
            menorHz = TaxaDaTela.Menor(tela);
        }
        hz = TaxaDaTela.Ler(tela);
        try { preferirE = PreferenciaECores.Ligada(); } catch (Win32Exception) { preferirE = false; }
        bateria = Bateria.Resumo();
    }

    static void Marcar(Button b, bool ativo)
    {
        b.BackColor = ativo ? Azul : Painel;
        b.ForeColor = ativo ? Color.White : Tinta;
    }

    void AtualizarBotoes()
    {
        foreach (var b in botoes) Marcar(b.Value, b.Key == limite);
        Marcar(ventoAcer, !sensor.ControlarVentoinha);
        Marcar(ventoCurva, sensor.ControlarVentoinha);
        Marcar(normalModo, !preferirE);
        Marcar(economia, preferirE);
        hzMenor.Text = menorHz + " Hz";
        hzMaior.Text = maiorHz + " Hz";
        hzMaior.Visible = maiorHz != menorHz;
        Marcar(hzMenor, hz == menorHz);
        Marcar(hzMaior, hz == maiorHz);
        ligarSensor.Visible = sensor.Temperatura == 0;
        ligarSensor.Text = sensor.Ligado ? "Aguardando..." : "Ligar temperatura";
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        new Thread(Leituras) { IsBackground = true }.Start();

        // Já começa com a temperatura e a última escolha da ventoinha.
        sensor.Ligar();
        sensor.ControlarVentoinha = Preferencias.Ler("Ventoinha", 0) != 0;
        AtualizarBotoes();
    }

    // Roda fora da thread da janela: a placa de vídeo pode levar meio segundo para responder
    // quando está dormindo, e isso travava a tela.
    void Leituras()
    {
        while (!encerrar)
        {
            var tempo = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                if (leitor.Atualizar())
                {
                    var copia = leitor.Nucleos.Select(n => new Nucleo { Indice = n.Indice, Fisico = n.Fisico, Desempenho = n.Desempenho, Mhz = n.Mhz, Uso = n.Uso }).ToList();
                    BeginInvoke((Action)(() => { if (!encerrar) Atualizar(copia); }));
                }
            }
            catch (InvalidOperationException) { break; } // a janela foi fechada
            uint graus, mhz;
            PlacaDeVideo.Ler(out graus, out mhz);
            gpuTemp = graus;
            gpuMhz = mhz;
            while (!encerrar && tempo.ElapsedMilliseconds < 1000) Thread.Sleep(20);
        }
        leitor.Dispose();
    }

    void Atualizar(List<Nucleo> leitura)
    {
        nucleos = leitura;
        LerEconomia();

        // Outro programa, ou a troca do plano de energia, pode ter mudado o limite.
        uint atual;
        try { atual = LimiteDeClock.Ler(); } catch (Exception) { atual = limite; }
        if (atual != limite) { limite = atual; desdeTroca = 0; }
        desdeTroca++;

        mhzP = Media(true);
        mhzE = Media(false);
        usoTotal = nucleos.Average(n => n.Uso);
        int temp = sensor.Temperatura;
        maxima = Math.Max(maxima, temp);

        historico.Add(new Ponto { Mhz = mhzP, Temp = temp, Limite = limite });
        if (historico.Count > PontosNoGrafico) historico.RemoveAt(0);

        // Núcleo quase parado fica de fora: o clock dele é medido em poucos instantes.
        if (desdeTroca > EsperaAposTroca)
            picos[limite] = Math.Max(Pico(limite), nucleos.Where(n => n.Uso >= 1).Select(n => n.Mhz).DefaultIfEmpty(0).Max());

        if (desdeTroca > EsperaAposTroca && usoTotal >= UsoMinimo)
        {
            Resultado r;
            if (!resultados.TryGetValue(limite, out r)) resultados[limite] = r = new Resultado();
            r.Segundos++;
            r.Mhz += (mhzP - r.Mhz) / r.Segundos;
            r.Uso += (usoTotal - r.Uso) / r.Segundos;
            if (temp > 0)
            {
                r.SegundosTemp++;
                r.Temp += (temp - r.Temp) / r.SegundosTemp;
                r.Maxima = Math.Max(r.Maxima, temp);
            }
        }
        AtualizarBotoes();
        Invalidate();
    }

    double Pico(uint mhz)
    {
        double v;
        return picos.TryGetValue(mhz, out v) ? v : 0;
    }

    // Média pesada pelo uso: núcleo parado não puxa o número para baixo.
    double Media(bool desempenho)
    {
        double soma = 0, peso = 0;
        foreach (var n in nucleos)
            if (n.Desempenho == desempenho && n.Mhz > 0) { soma += n.Mhz * (n.Uso + 0.1); peso += n.Uso + 0.1; }
        return peso == 0 ? 0 : soma / peso;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int temp = sensor.Temperatura;
        maxima = Math.Max(maxima, temp); // pode ter chegado leitura nova desde o último segundo

        var pedido = e.ClipRectangle;
        pedido.Offset(-margem.X, -margem.Y);
        g.TranslateTransform(margem.X, margem.Y);
        if (pedido.IntersectsWith(Area(0, 0, 940, 330)))
        {
            Cartao(g, 16, "Clock dos P-cores", mhzP > 0 ? Ghz(mhzP) : "...", (Pico(limite) > 0 ? "Máx. " + (Pico(limite) / 1000).ToString("0.00") + "  ·  " : "") + (limite == 0 ? "sem limite" : "limite " + Nome(limite)));
            Cartao(g, 198, "Clock dos E-cores", mhzE > 0 ? Ghz(mhzE) : "...", "Uso total: " + usoTotal.ToString("0") + "%");
            Cartao(g, 380, "Temperatura da CPU", temp > 0 ? temp + " °C" : "", temp > 0 ? (temp >= 95 ? "⚠ No limite  ·  máx. " : "Máxima: ") + maxima + " °C" : "", temp >= 95);
            Cartao(g, 562, "Placa de vídeo", gpuTemp > 0 ? gpuTemp + " °C" : "—", gpuTemp > 0 ? gpuMhz + " MHz" : "Sem leitura");
            Cartao(g, 744, "Ventoinhas (RPM)", sensor.VentoinhaCpu > 0 || sensor.VentoinhaGpu > 0 ? sensor.VentoinhaCpu + " / " + sensor.VentoinhaGpu : "—",
                temp > 0 ? "CPU / vídeo" + (sensor.Velocidade > 0 ? "  ·  em " + sensor.Velocidade + "%" : "") : "Ligue a temperatura");

            DesenharNucleos(g);
        }
        if (pedido.IntersectsWith(Graficos))
        {
            Grafico(g, new Rectangle(16, 336, 446, 160), "Clock dos P-cores (GHz)", p => p.Mhz / 1000, 0, 6, 2, "0.00", " GHz", "Sem dados ainda");
            Grafico(g, new Rectangle(478, 336, 446, 160), "Temperatura da CPU (°C)", p => p.Temp, 30, 110, 20, "0", " °C",
                sensor.Erro ?? "Lendo o sensor...");
        }
        if (!pedido.IntersectsWith(Area(0, 500, 940, 366))) return;
        Comparacao(g);
        Escrever(g, "Limite de clock (vale na tomada e na bateria)", normal, Tinta2, 16, 664);
        Escrever(g, "MHz" + (ModoJogo.Jogo != null ? "  ·  em jogo: " + ModoJogo.Jogo : ", na tomada"), normal, Tinta2, 654, 664);
        Escrever(g, "Modo de uso", normal, Tinta2, 16, 730);
        Escrever(g, "Ventoinha", normal, Tinta2, 16, 796);
        Escrever(g, SituacaoVentoinha(temp), normal, Tinta, 360, 827);
        Escrever(g, "Taxa da tela", normal, Tinta2, 250, 730);
        Escrever(g, bateria, normal, Tinta, 440, 761);
    }

    string SituacaoVentoinha(int temp)
    {
        if (!sensor.ControlarVentoinha) return "A Acer decide a velocidade.";
        if (temp == 0) return "Aguardando a temperatura...";
        if (sensor.Velocidade < 0) return "⚠ O notebook recusou o comando. A Acer continua no controle.";
        bool fora = Bateria.EmUso();
        if (sensor.Velocidade == 0) return (fora ? "Na bateria, abaixo de " : "Abaixo de ") + CurvaVentoinha.Inicio(fora) + " °C: a Acer decide a velocidade.";
        return (fora ? "Na bateria, meta: " : "Meta: ") + CurvaVentoinha.MetaRpm(Math.Max(temp, (int)gpuTemp), fora) + " RPM  ·  ventoinhas em " + sensor.Velocidade + "%";
    }

    // Com o controle ligado, fechar só esconde a tela: a ventoinha depende do programa.
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing && sensor.ControlarVentoinha) { e.Cancel = true; Hide(); }
        base.OnFormClosing(e);
    }

    void Cartao(Graphics g, int x, string titulo, string valor, string detalhe, bool alerta = false)
    {
        Quadro(g, x, 16, 176, 88, alerta ? Critico : Linha);
        Escrever(g, titulo, pequena, Tinta2, x + 10, 24);
        Escrever(g, valor, grande, Tinta, x + 7, 41);
        Escrever(g, detalhe, pequena, Tinta2, x + 10, 78);
    }

    void DesenharNucleos(Graphics g)
    {
        Escrever(g, "Núcleos (a barra é o uso)", normal, Tinta2, 16, 114);
        int p = 0, ec = 0;
        // Cada P-core aparece no Windows como dois processadores: mostra o mais ocupado.
        foreach (var grupo in nucleos.GroupBy(n => n.Fisico))
        {
            var n = grupo.OrderByDescending(q => q.Uso).First();
            int i = n.Desempenho ? p++ : ec++;
            int linha = (n.Desempenho ? 0 : 1) + i / 8;
            int x = 16 + i % 8 * 114, y = 138 + linha * 62;
            Quadro(g, x, y, 110, 56, Linha);
            Escrever(g, (n.Desempenho ? "P" : "E") + (i + 1), pequena, Tinta2, x + 7, y + 5);
            string uso = n.Uso.ToString("0") + "%";
            Escrever(g, uso, pequena, Tinta2, x + 103 - (int)(g.MeasureString(uso, pequena).Width / escala), y + 5);
            Escrever(g, n.Mhz > 0 ? Ghz(n.Mhz) : "Parado", forte, n.Mhz > 0 ? Tinta : Tinta2, x + 6, y + 22);
            Barra(g, x + 8, y + 46, 94, 4, Linha);
            if (n.Uso >= 1) Barra(g, x + 8, y + 46, 94 * n.Uso / 100, 4, Azul);
        }
    }

    void Grafico(Graphics g, Rectangle r, string titulo, Func<Ponto, double> valor, double min, double max, double passo, string formato, string unidade, string vazio)
    {
        Quadro(g, r.X, r.Y, r.Width, r.Height, Linha);
        Escrever(g, titulo, normal, Tinta, r.X + 10, r.Y + 7);
        float esq = E(r.X + 40), dir = E(r.Right - 14), topo = E(r.Y + 36), baixo = E(r.Bottom - 24);
        Func<double, float> py = v => baixo - (float)((Math.Max(min, Math.Min(max, v)) - min) / (max - min)) * (baixo - topo);
        Func<int, float> px = i => dir - (historico.Count - 1 - i) * (dir - esq) / (PontosNoGrafico - 1);

        using (var grade = new Pen(Linha))
            for (double v = min; v <= max + 0.01; v += passo)
            {
                g.DrawLine(grade, esq, py(v), dir, py(v));
                Escrever(g, v.ToString("0"), pequena, Tinta2, r.X + 10, (int)(py(v) / escala) - 8);
            }
        Escrever(g, "3 min atrás", pequena, Tinta2, r.X + 36, r.Bottom - 20);
        Escrever(g, "agora", pequena, Tinta2, r.Right - 50, r.Bottom - 20);

        if (!historico.Any(p => valor(p) > 0)) { Escrever(g, vazio, normal, Tinta2, r.X + 60, r.Y + 70); return; }

        // Leitura ausente (0) interrompe a linha em vez de desenhar uma queda falsa.
        using (var caneta = new Pen(Azul, 2 * escala) { LineJoin = LineJoin.Round })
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
        using (var guia = new Pen(Tinta2)) g.DrawLine(guia, px(k), topo, px(k), baixo);
        using (var cor = new SolidBrush(Azul)) g.FillEllipse(cor, px(k) - E(4), py(valor(alvo)) - E(4), E(8), E(8));
        string texto = valor(alvo).ToString(formato) + unidade + "  ·  " + (historico.Count - 1 - k) + " s atrás  ·  " + NomeNoTexto(alvo.Limite);
        Escrever(g, texto, pequena, Tinta, r.Right - 12 - (int)(g.MeasureString(texto, pequena).Width / escala), r.Y + 9);
    }

    void Comparacao(Graphics g)
    {
        Quadro(g, 16, 506, 908, 148, Linha);
        Escrever(g, "Comparação dos limites testados", normal, Tinta, 26, 513);
        Escrever(g, "Só conta com uso total acima de " + UsoMinimo + "%", pequena, Tinta2, 250, 515);
        int[] col = { 26, 150, 262, 376, 496, 612, 736 };
        string[] titulos = { "Limite", "Tempo medido", "Clock médio", "Clock máximo", "Temp. média", "Temp. máxima", "Uso médio" };
        for (int i = 0; i < col.Length; i++) Escrever(g, titulos[i], pequena, Tinta2, col[i], 538);
        if (resultados.Count == 0)
        {
            Escrever(g, "Abra um jogo ou render, use alguns minutos em cada limite e compare aqui.", normal, Tinta2, 26, 566);
            return;
        }
        // Cabem 5 linhas: mostra o limite atual e os outros com mais tempo medido.
        var linhas = resultados.OrderByDescending(r => r.Key == limite).ThenByDescending(r => r.Value.Segundos).Take(5)
            .OrderByDescending(r => r.Key == 0 ? uint.MaxValue : r.Key);
        int y = 556;
        foreach (var l in linhas)
        {
            var r = l.Value;
            Color cor = l.Key == limite ? Tinta : Tinta2;
            string[] v = { Nome(l.Key) + (l.Key == limite ? " (atual)" : ""), r.Segundos / 60 + " min " + r.Segundos % 60 + " s", Ghz(r.Mhz), Ghz(Pico(l.Key)),
                r.SegundosTemp > 0 ? r.Temp.ToString("0") + " °C" : "—", r.SegundosTemp > 0 ? r.Maxima.ToString("0") + " °C" : "—", r.Uso.ToString("0") + "%" };
            for (int i = 0; i < col.Length; i++) Escrever(g, v[i], pequena, cor, col[i], y);
            y += 18;
        }
    }

    void Quadro(Graphics g, int x, int y, int l, int a, Color borda)
    {
        using (var fundo = new SolidBrush(Painel)) g.FillRectangle(fundo, E(x), E(y), E(l), E(a));
        using (var c = new Pen(borda)) g.DrawRectangle(c, E(x), E(y), E(l), E(a));
    }

    void Barra(Graphics g, double x, double y, double l, double a, Color cor)
    {
        using (var b = new SolidBrush(cor)) g.FillRectangle(b, E(x), E(y), E(l), E(a));
    }

    void Escrever(Graphics g, string t, Font f, Color cor, int x, int y)
    {
        using (var b = new SolidBrush(cor)) g.DrawString(t, f, b, E(x), E(y));
    }

    Rectangle Area(int x, int y, int l, int a) { return new Rectangle(E(x), E(y), E(l), E(a)); }
    Rectangle Graficos { get { return Area(14, 334, 914, 165); } }

    // O mouse só muda os gráficos, então só eles são redesenhados.
    void MoverMouse(Point p)
    {
        p.Offset(-margem.X, -margem.Y);
        bool dentro = Graficos.Contains(p) || Graficos.Contains(mouse);
        mouse = p;
        if (!dentro) return;
        var area = Graficos;
        area.Offset(margem);
        Invalidate(area);
    }

    protected override void OnMouseMove(MouseEventArgs e) { MoverMouse(e.Location); base.OnMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e) { MoverMouse(new Point(-1, -1)); base.OnMouseLeave(e); }

    protected override void Dispose(bool descartar)
    {
        if (descartar)
        {
            encerrar = true; // a outra thread termina a leitura em curso e libera o leitor
            sensor.Dispose();
            dica.Dispose();
            foreach (var f in new[] { pequena, normal, forte, grande }) f.Dispose();
            Icon = null; // o ícone é do programa principal
        }
        base.Dispose(descartar);
    }
}
