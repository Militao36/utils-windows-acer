using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Bandeja invisível: recebe os atalhos do Windows, mostra o ícone perto do relógio e cuida do que
// funciona com a tela fechada (ventoinha, avisos e resumo dos jogos).
class Bandeja : NativeWindow, IDisposable
{
    const int QuantidadeAtalhos = 4; // aumente até 9 se quiser mais áreas
    const int WM_HOTKEY = 0x0312, WM_POWERBROADCAST = 0x0218, EnergiaMudou = 0x000A, WM_AJUSTAR = 0x8001;
    const uint MOD_ALT = 0x1, MOD_NOREPEAT = 0x4000;
    public static readonly int MsgAbrir = RegisterWindowMessage("UtilsWindowsAcer_Abrir");

    readonly NotifyIcon icone = new();
    readonly System.Windows.Forms.Timer jogos = new() { Interval = 3000 };
    readonly System.Windows.Forms.Timer relogio = new() { Interval = 2000 };
    readonly SensorAcer sensor = new();
    readonly Icon iconeNormal;
    Medicoes medicoes;
    TelaPrincipal monitor;

    const int Quente = 95;                 // °C
    const int SegundosQuente = 30;         // tempo acima disso até avisar
    const int MinutosEntreAvisos = 15;
    int mostrado;                          // número no ícone; 0 = ícone normal
    bool mostradoQuente;
    DateTime quenteDesde = DateTime.MaxValue, proximoAvisoDeCalor;
    DateTime proximaLigacao = DateTime.UtcNow.AddMinutes(1), proximaVersao = DateTime.UtcNow.AddSeconds(30);
    Version avisada;
    Action aoClicar;                       // o que o balão atual abre
    volatile ResumoDoJogo resumo;

    public static bool TemperaturaNoIcone
    {
        get { return Preferencias.Ler("TemperaturaNoIcone", 1) != 0; }
        set { Preferencias.Gravar("TemperaturaNoIcone", value ? 1 : 0); }
    }

    public static bool AvisarCalor
    {
        get { return Preferencias.Ler("AvisarCalor", 1) != 0; }
        set { Preferencias.Gravar("AvisarCalor", value ? 1 : 0); }
    }

    public static bool MostrarResumo
    {
        get { return Preferencias.Ler("ResumoDoJogo", 1) != 0; }
        set { Preferencias.Gravar("ResumoDoJogo", value ? 1 : 0); }
    }

    public Bandeja(bool mostrar)
    {
        CreateHandle(new CreateParams());

        var iniciar = new ToolStripMenuItem("Iniciar com o Windows");
        iniciar.Click += delegate { AlternarInicio(); };
        var menu = new ContextMenuStrip();
        menu.Items.Add("Abrir", null, delegate { AbrirMonitor(); });
        menu.Items.Add(iniciar);
        menu.Items.Add("Desinstalar...", null, delegate { if (Instalacao.Desinstalar()) Application.Exit(); });
        menu.Items.Add("Sair", null, delegate { Application.Exit(); });
        menu.Opening += delegate { iniciar.Checked = Inicio.Ativo; };

        using (var ico = typeof(Bandeja).Assembly.GetManifestResourceStream("icone.ico"))
            icone.Icon = iconeNormal = new Icon(ico, SystemInformation.SmallIconSize);
        icone.Text = Nome;
        icone.BalloonTipClicked += delegate { aoClicar?.Invoke(); };
        icone.ContextMenuStrip = menu;
        icone.DoubleClick += delegate { AbrirMonitor(); };
        icone.Visible = true;

        PostMessage(Handle, WM_AJUSTAR, IntPtr.Zero, IntPtr.Zero); // a energia pode ter mudado com o programa fechado

        var falhas = new List<string>();
        for (int n = 1; n <= QuantidadeAtalhos; n++)
            if (!RegisterHotKey(Handle, n, MOD_ALT | MOD_NOREPEAT, (uint)('0' + n)))
                falhas.Add($"Alt+{n}");

        if (falhas.Count > 0)
            Avisar("Atalho ocupado", "Outro programa já usa: " + string.Join(", ", falhas), ToolTipIcon.Warning);

        jogos.Tick += delegate { VerificarJogo(); };
        jogos.Start();

        // Já começa com a última escolha da ventoinha, mesmo sem abrir a tela.
        if (Modelo.ControlaVentoinha && (Modelo.Testado || Preferencias.Ler("VentoinhaAceita", 0) != 0)
            && Preferencias.Ler("Ventoinha", 0) is >= 0 and <= 3 and var perfil) sensor.Perfil = (PerfilVentoinha)perfil;
        sensor.Ligar();
        relogio.Tick += delegate { Acompanhar(); };
        relogio.Start();
        if (mostrar) AbrirMonitor();
    }

    static string Nome => $"Utils Windows Acer - Alt+1 a Alt+{QuantidadeAtalhos}";

    void Avisar(string titulo, string texto, ToolTipIcon tipo = ToolTipIcon.Info, Action clique = null)
    {
        aoClicar = clique;
        icone.ShowBalloonTip(5000, titulo, texto, tipo);
    }

    Medicoes Medir()
    {
        if (medicoes != null) return medicoes;
        medicoes = new Medicoes();
        medicoes.Nova += l => resumo?.Somar(l, sensor.Temperatura);
        return medicoes;
    }

    // A cada 2 segundos.
    void Acompanhar()
    {
        var agora = DateTime.UtcNow;
        int temp = sensor.Temperatura;
        AtualizarIcone(temp);

        if (temp < Quente) quenteDesde = DateTime.MaxValue;
        else if (quenteDesde == DateTime.MaxValue) quenteDesde = agora;
        else if (AvisarCalor && agora >= proximoAvisoDeCalor && (agora - quenteDesde).TotalSeconds >= SegundosQuente)
        {
            proximoAvisoDeCalor = agora.AddMinutes(MinutosEntreAvisos);
            Avisar("Processador muito quente", $"Está em {temp} °C há mais de {SegundosQuente} segundos. Um limite de clock menor ou a ventoinha no Máximo ajudam.", ToolTipIcon.Warning, AbrirMonitor);
        }

        if (agora >= proximaLigacao) // o leitor pode ter demorado a iniciar com o Windows
        {
            proximaLigacao = agora.AddMinutes(1);
            if (!sensor.Ligado && Instalacao.Existe) sensor.Ligar();
        }
        if (agora >= proximaVersao)
        {
            proximaVersao = agora.AddDays(1);
            if (VersaoNova.Ligada) ProcurarVersao();
        }
    }

    void AtualizarIcone(int temp)
    {
        string texto = temp <= 0 ? Nome : $"Processador {temp} °C"
            + (sensor.Video > 0 ? $"  ·  vídeo {sensor.Video} °C" : "") + (sensor.VentoinhaCpu > 0 ? $"  ·  {sensor.VentoinhaCpu} RPM" : "");
        if (icone.Text != texto) icone.Text = texto; // o Windows aceita até 63 letras

        int numero = TemperaturaNoIcone ? temp : 0;
        bool quente = temp >= Quente;
        if (numero == mostrado && quente == mostradoQuente) return;
        mostrado = numero;
        mostradoQuente = quente;
        var velho = icone.Icon;
        icone.Icon = numero > 0 ? IconeDeTemperatura.Criar(numero, quente) : iconeNormal;
        if (velho != iconeNormal) velho.Dispose();
    }

    async void ProcurarVersao()
    {
        try
        {
            var nova = await VersaoNova.Procurar();
            if (nova == null || nova == avisada) return;
            avisada = nova;
            Avisar("Versão nova disponível", $"Saiu a versão {nova}. Clique para ver no GitHub.", ToolTipIcon.Info, () => Projeto.Abrir(Projeto.Baixar));
        }
        catch (Exception) { proximaVersao = DateTime.UtcNow.AddHours(1); } // sem internet: tenta depois
    }

    void AjustarEconomia()
    {
        try
        {
            string aviso = EconomiaAutomatica.Ajustar(Bateria.EmUso(), Screen.PrimaryScreen.DeviceName);
            if (aviso != null) Avisar("Utils Windows Acer", aviso);
        }
        catch (Exception e) { Avisar("Economia automática falhou", e.Message, ToolTipIcon.Warning); }
    }

    void AbrirMonitor()
    {
        if (monitor == null || monitor.IsDisposed)
        {
            try { monitor = new TelaPrincipal(iconeNormal, sensor, Medir()); }
            catch (Exception e)
            {
                MessageBox.Show(e.Message, "Utils Windows Acer", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
        }
        monitor.Show();
        if (monitor.WindowState == FormWindowState.Minimized) monitor.WindowState = FormWindowState.Maximized;
        monitor.Activate();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY) AreasDeTrabalho.IrPara(m.WParam.ToInt32() - 1, Handle);
        // O Windows avisa ao ligar ou tirar da tomada. O ajuste demora um pouco (a tela pisca),
        // então fica para depois de responder ao aviso.
        if (m.Msg == WM_POWERBROADCAST && m.WParam.ToInt32() == EnergiaMudou) PostMessage(Handle, WM_AJUSTAR, IntPtr.Zero, IntPtr.Zero);
        if (m.Msg == WM_AJUSTAR) AjustarEconomia();
        if (m.Msg == MsgAbrir) AbrirMonitor();
        base.WndProc(ref m);
    }

    void AlternarInicio()
    {
        try { if (Inicio.Ativo) Inicio.Desligar(); else Inicio.Ligar(); }
        catch (Exception e) { Avisar("Não foi possível mudar a inicialização", e.Message, ToolTipIcon.Warning); }
    }

    void VerificarJogo()
    {
        try
        {
            string aviso = ModoJogo.Verificar(!Bateria.EmUso());
            string fim = AcompanharJogo();
            if (fim != null) Avisar($"Resumo: {Cortar(resumoAnterior)}", aviso == null ? fim : fim + "\n" + aviso, ToolTipIcon.Info, AbrirMonitor);
            else if (aviso != null) Avisar("Utils Windows Acer", aviso);
        }
        catch (Exception e)
        {
            jogos.Stop(); // não repete o mesmo erro a cada 3 segundos
            Avisar("Ajuste para jogos desligado", e.Message, ToolTipIcon.Warning);
        }
    }

    string resumoAnterior;

    // Começa e termina o resumo. Devolve o texto dele quando um jogo fecha, ou null.
    string AcompanharJogo()
    {
        if (ModoJogo.Jogo == resumo?.Jogo) return null;
        var fechado = resumo;
        resumo = ModoJogo.Jogo == null ? null : new ResumoDoJogo(ModoJogo.Jogo);
        if (resumo != null) Medir();
        if (medicoes != null) medicoes.EmJogo = resumo != null;
        if (fechado is not { Vale: true }) return null;
        ResumoDoJogo.Ultimo = fechado;
        resumoAnterior = fechado.Jogo;
        return MostrarResumo ? fechado.Aviso() : null;
    }

    // O título do balão aceita até 63 letras.
    static string Cortar(string t) => t.Length <= 50 ? t : t.Substring(0, 50) + "...";

    public void Dispose()
    {
        jogos.Dispose();
        relogio.Dispose();
        sensor.Dispose(); // o leitor percebe e devolve a ventoinha à Acer
        medicoes?.Dispose();
        try { ModoJogo.Encerrar(); } catch (Exception) { } // está fechando: não há o que mostrar
        for (int n = 1; n <= QuantidadeAtalhos; n++) UnregisterHotKey(Handle, n);
        icone.Visible = false;
        icone.Dispose();
        DestroyHandle();
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string nome);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint tecla);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
}
