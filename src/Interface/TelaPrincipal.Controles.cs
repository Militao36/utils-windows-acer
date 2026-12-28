// Botões e campos da tela, e como tudo se ajusta ao tamanho da janela.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class TelaPrincipal
{
    const int VisaoGeral = 0, Nucleos = 1;

    // Tudo é desenhado numa folha de Largura x Altura, ampliada para caber na janela.
    const int Largura = 1280, Altura = 724;
    const int Margem = 24, Coluna = 400, TopoPaineis = 424; // os três painéis de ajuste, lado a lado
    readonly Dictionary<Control, Rectangle> lugares = new Dictionary<Control, Rectangle>();
    readonly Dictionary<Control, int> paginas = new Dictionary<Control, int>(); // aba de cada controle
    readonly Dictionary<uint, BotaoPlano> botoes = new Dictionary<uint, BotaoPlano>();
    readonly BotaoPlano[] abas;
    readonly BotaoPlano religar, normalModo, economia, hzMenor, hzMaior, ventoAcer, ventoCurva;
    readonly MenuSuperior menu;
    readonly ToolTip dica = new ToolTip();
    Font pequena, normal, forte, grande;
    float escala;
    Point margem;
    int aba;

    public TelaPrincipal(Icon icone)
    {
        using (var g = CreateGraphics()) escala = g.DpiX / 96f;
        CriarFontes();
        Text = "Utils Windows Acer " + new Version(Application.ProductVersion).ToString(3);
        Icon = icone;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Tema.Fundo;
        ForeColor = Tema.Tinta;
        DoubleBuffered = true;
        ResizeRedraw = true;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(900, 600);
        limite = LimiteDeClock.Ler();

        abas = new[]
        {
            Botao(-1, "Visão geral", Margem, 14, 120, delegate { MostrarAba(VisaoGeral); }),
            Botao(-1, "Núcleos", Margem + 128, 14, 120, delegate { MostrarAba(Nucleos); })
        };
        foreach (var b in abas) b.BackColor = Tema.Fundo;
        religar = Botao(VisaoGeral, "Tentar de novo", 176, 102, 130, delegate { sensor.Ligar(); AtualizarBotoes(); });

        // Desempenho
        int x = Margem + 16, i = 0;
        foreach (uint mhz in new uint[] { 0, 4200, 4000, 3800, 3500, 3000 })
        {
            uint valor = mhz;
            botoes[mhz] = Botao(VisaoGeral, Nome(mhz), x + i % 3 * 124, TopoPaineis + 70 + i / 3 * 40, 116, delegate { Aplicar(valor); });
            i++;
        }
        var outro = new SeletorMhz(limite == 0 ? 4000 : limite) { AccessibleName = "Outro limite de clock" };
        Colocar(outro, VisaoGeral, x, TopoPaineis + 158, 180, 32);
        Botao(VisaoGeral, "Usar este valor", x + 188, TopoPaineis + 158, 176, delegate { Aplicar(outro.Valor); });
        var emJogo = Alternar("Em jogos, mudar para", x, TopoPaineis + 222, 200, ModoJogo.Ligado);
        emJogo.CheckedChanged += delegate { ModoJogo.Ligado = emJogo.Checked; };
        dica.SetToolTip(emJogo, "Troca o limite quando um jogo abre e volta ao anterior quando ele fecha. Só na tomada. Se um jogo não for reconhecido, use o menu Jogos.");
        var mhzJogo = new SeletorMhz(ModoJogo.Mhz) { AccessibleName = "Limite de clock em jogos" };
        mhzJogo.Mudou += delegate { ModoJogo.Mhz = mhzJogo.Valor; };
        Colocar(mhzJogo, VisaoGeral, x + 208, TopoPaineis + 219, 156, 32);

        // Ventoinha
        x += Coluna + 16;
        ventoAcer = Botao(VisaoGeral, "Automática (Acer)", x, TopoPaineis + 70, 180, delegate { ControlarVentoinha(false); });
        ventoCurva = Botao(VisaoGeral, "Subir aos poucos", x + 188, TopoPaineis + 70, 180, delegate { ControlarVentoinha(true); });
        dica.SetToolTip(ventoCurva, "Começa de leve em " + CurvaVentoinha.Inicio(false) + " °C, ou em " + CurvaVentoinha.Inicio(true) + " °C na bateria. Continua valendo com esta tela fechada.");

        // Energia
        x += Coluna + 16;
        normalModo = Botao(VisaoGeral, "Normal", x, TopoPaineis + 70, 180, delegate { Modo(false); });
        economia = Botao(VisaoGeral, "Economia", x + 188, TopoPaineis + 70, 180, delegate { Modo(true); });
        dica.SetToolTip(normalModo, "Tela na taxa máxima. O Windows escolhe os núcleos.");
        dica.SetToolTip(economia, "Tela a 60 Hz. Na bateria, o Windows prefere os E-cores.");
        hzMenor = Botao(VisaoGeral, "", x, TopoPaineis + 146, 180, delegate { Tentar(() => TaxaDaTela.Definir(tela, menorHz)); });
        hzMaior = Botao(VisaoGeral, "", x + 188, TopoPaineis + 146, 180, delegate { Tentar(() => TaxaDaTela.Definir(tela, maiorHz)); });
        var automatica = Alternar("Economia automática fora da tomada", x, TopoPaineis + 222, 368, EconomiaAutomatica.Ligada);
        automatica.CheckedChanged += delegate { EconomiaAutomatica.Ligada = automatica.Checked; };

        Botao(Nucleos, "Zerar", 1156, 410, 84, delegate { ZerarMedidas(); });

        menu = new MenuSuperior();
        MainMenuStrip = menu;
        Controls.Add(menu);
        ClientSize = new Size(E(Largura), E(Altura) + menu.Height);

        LerEconomia();
        MostrarAba(VisaoGeral);
        ActiveControl = abas[0];
        WindowState = FormWindowState.Maximized;
        Ajustar();
    }

    void MostrarAba(int nova)
    {
        aba = nova;
        for (int i = 0; i < abas.Length; i++) abas[i].Marcado = i == aba;
        foreach (var p in paginas) p.Key.Visible = p.Value < 0 || p.Value == aba;
        AtualizarBotoes();
        Invalidate();
    }

    void AtualizarBotoes()
    {
        foreach (var b in botoes) b.Value.Marcado = b.Key == limite;
        ventoAcer.Marcado = !sensor.ControlarVentoinha;
        ventoCurva.Marcado = sensor.ControlarVentoinha;
        normalModo.Marcado = !preferirE;
        economia.Marcado = preferirE;
        hzMenor.Text = menorHz + " Hz";
        hzMaior.Text = maiorHz + " Hz";
        hzMenor.Marcado = hz == menorHz;
        hzMaior.Marcado = hz == maiorHz;
        hzMaior.Visible = aba == VisaoGeral && maiorHz != menorHz;
        religar.Visible = aba == VisaoGeral && !sensor.Ligado && sensor.Erro != null;
    }

    BotaoPlano Botao(int pagina, string texto, int x, int y, int largura, EventHandler clique)
    {
        var b = new BotaoPlano { Text = texto };
        b.Click += clique;
        Colocar(b, pagina, x, y, largura, 32);
        return b;
    }

    Chave Alternar(string texto, int x, int y, int largura, bool ligada)
    {
        var c = new Chave { Text = texto, Checked = ligada };
        Colocar(c, VisaoGeral, x, y, largura, 26);
        return c;
    }

    void Colocar(Control c, int pagina, int x, int y, int largura, int altura)
    {
        lugares[c] = new Rectangle(x, y, largura, altura);
        paginas[c] = pagina;
        c.Font = normal;
        Controls.Add(c);
    }

    // Tamanhos em pixels, para acompanhar a escala da folha.
    void CriarFontes()
    {
        Func<string, float, Font> f = (nome, pontos) => new Font(nome, pontos * 96 / 72 * escala, GraphicsUnit.Pixel);
        pequena = f("Segoe UI", 8.5f);
        normal = f("Segoe UI", 9.5f);
        forte = f("Segoe UI Semibold", 11f);
        grande = f("Segoe UI Semibold", 22f);
    }

    protected override void OnClientSizeChanged(EventArgs e)
    {
        base.OnClientSizeChanged(e);
        Ajustar();
    }

    // Amplia a folha até o tamanho da janela e a centraliza.
    void Ajustar()
    {
        if (menu == null || WindowState == FormWindowState.Minimized || ClientSize.Width == 0) return;
        float nova = Math.Min(ClientSize.Width / (float)Largura, (ClientSize.Height - menu.Height) / (float)Altura);
        SuspendLayout();
        if (Math.Abs(nova - escala) > 0.001f)
        {
            escala = nova;
            var velhas = new[] { pequena, normal, forte, grande };
            CriarFontes();
            foreach (Control c in lugares.Keys) c.Font = normal;
            foreach (var f in velhas) f.Dispose();
        }
        margem = new Point((ClientSize.Width - E(Largura)) / 2, menu.Height + (ClientSize.Height - menu.Height - E(Altura)) / 2);
        foreach (var l in lugares) Posicionar(l.Key, l.Value);
        ResumeLayout();
        Invalidate();
    }

    void Posicionar(Control c, Rectangle r)
    {
        c.SetBounds(margem.X + E(r.X), margem.Y + E(r.Y), E(r.Width), E(r.Height));
    }

    int E(double v) { return (int)Math.Round(v * escala); }

    // Barra de título escura, como o resto. Versões antigas do Windows ignoram o pedido.
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        const int TemaEscuro = 20;
        int sim = 1;
        DwmSetWindowAttribute(Handle, TemaEscuro, ref sim, 4);
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int atributo, ref int valor, int tamanho);
}
