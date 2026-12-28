// Utils Windows Acer: Alt+1 .. Alt+4 trocam de área de trabalho, e uma tela monitora e ajusta
// clock, ventoinha e economia de bateria.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("Utils Windows Acer")]
[assembly: System.Reflection.AssemblyProduct("Utils Windows Acer")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]

static class Programa
{
    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length == 2 && args[0] == SensorAcer.Argumento) { SensorAcer.Enviar(args[1]); return; }

        SetProcessDPIAware();
        bool primeiro;
        using (new Mutex(true, "UtilsWindowsAcer_InstanciaUnica", out primeiro))
        {
            Application.EnableVisualStyles();
            if (!primeiro) { JaAberto(); return; }
            if (!FecharNomeAntigo()) return;
            try
            {
                Inicio.MigrarDoNomeAntigo();
                Inicio.AtualizarCopia();
            }
            catch (Exception e) { MessageBox.Show("Não foi possível atualizar a inicialização com o Windows: " + e.Message, "Utils Windows Acer"); }
            bool mostrar = args.Length == 0 || args[0] != Inicio.Argumento;
            using (new Janela(mostrar)) Application.Run();
        }
    }

    // Abrir de novo mostra a tela do que já está rodando.
    static void JaAberto()
    {
        if (Inicio.Ativo && !Inicio.CopiaEmDia)
            MessageBox.Show("Outra versão está aberta. Clique com o botão direito no ícone perto do relógio, escolha Sair e abra esta de novo.", "Utils Windows Acer");
        else PostMessage((IntPtr)0xFFFF, Janela.MsgAbrir, IntPtr.Zero, IntPtr.Zero);
    }

    // Os dois juntos disputariam os atalhos e a ventoinha.
    static bool FecharNomeAntigo()
    {
        if (Process.GetProcessesByName("AtalhosDesktop").Length == 0) return true;
        if (MessageBox.Show("A versão antiga (AtalhosDesktop) está aberta. Fechar para continuar?", "Utils Windows Acer", MessageBoxButtons.OKCancel) != DialogResult.OK) return false;
        foreach (var p in Process.GetProcessesByName("AtalhosDesktop").OrderBy(p => p.StartTime))
        {
            // O primeiro é o programa; o outro é o leitor do sensor, que devolve a ventoinha
            // à Acer e fecha sozinho.
            if (p.WaitForExit(4000)) continue;
            p.Kill();
            p.WaitForExit(5000);
        }
        return true;
    }

    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
}

// Janela invisível: recebe os atalhos do Windows e mostra o ícone perto do relógio.
class Janela : NativeWindow, IDisposable
{
    const int QuantidadeAtalhos = 4; // aumente até 9 se quiser mais áreas
    const int WM_HOTKEY = 0x0312, WM_POWERBROADCAST = 0x0218, EnergiaMudou = 0x000A, WM_AJUSTAR = 0x8001;
    const uint MOD_ALT = 0x1, MOD_NOREPEAT = 0x4000;
    public static readonly int MsgAbrir = RegisterWindowMessage("UtilsWindowsAcer_Abrir");

    readonly NotifyIcon icone = new NotifyIcon();
    readonly System.Windows.Forms.Timer jogos = new System.Windows.Forms.Timer { Interval = 3000 };
    TelaMonitor monitor;

    public Janela(bool mostrar)
    {
        CreateHandle(new CreateParams());

        var iniciar = new ToolStripMenuItem("Iniciar com o Windows");
        iniciar.Click += delegate { AlternarInicio(); };
        var menu = new ContextMenuStrip();
        menu.Items.Add("Monitor do processador", null, delegate { AbrirMonitor(); });
        menu.Items.Add(iniciar);
        menu.Items.Add("Sair", null, delegate { Application.Exit(); });
        menu.Opening += delegate { iniciar.Checked = Inicio.Ativo; };

        using (var ico = typeof(Janela).Assembly.GetManifestResourceStream("icone.ico"))
            icone.Icon = new Icon(ico, SystemInformation.SmallIconSize);
        icone.Text = "Utils Windows Acer - Alt+1 a Alt+" + QuantidadeAtalhos + "";
        icone.ContextMenuStrip = menu;
        icone.DoubleClick += delegate { AbrirMonitor(); };
        icone.Visible = true;

        PostMessage(Handle, WM_AJUSTAR, IntPtr.Zero, IntPtr.Zero); // a energia pode ter mudado com o programa fechado

        var falhas = new List<string>();
        for (int n = 1; n <= QuantidadeAtalhos; n++)
            if (!RegisterHotKey(Handle, n, MOD_ALT | MOD_NOREPEAT, (uint)('0' + n)))
                falhas.Add("Alt+" + n);

        if (falhas.Count > 0)
            icone.ShowBalloonTip(5000, "Atalho ocupado",
                "Outro programa já usa: " + string.Join(", ", falhas), ToolTipIcon.Warning);

        jogos.Tick += delegate { VerificarJogo(); };
        jogos.Start();
        if (mostrar) AbrirMonitor();
    }

    void AjustarEconomia()
    {
        try
        {
            string aviso = EconomiaAutomatica.Ajustar(Bateria.EmUso(), Screen.PrimaryScreen.DeviceName);
            if (aviso != null) icone.ShowBalloonTip(4000, "Utils Windows Acer", aviso, ToolTipIcon.Info);
        }
        catch (Exception e) { icone.ShowBalloonTip(5000, "Economia automática falhou", e.Message, ToolTipIcon.Warning); }
    }

    void AbrirMonitor()
    {
        if (monitor == null || monitor.IsDisposed)
        {
            try { monitor = new TelaMonitor(icone.Icon); }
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
        catch (Exception e) { icone.ShowBalloonTip(5000, "Não foi possível mudar a inicialização", e.Message, ToolTipIcon.Warning); }
    }

    void VerificarJogo()
    {
        try
        {
            string aviso = ModoJogo.Verificar(!Bateria.EmUso());
            if (aviso != null) icone.ShowBalloonTip(4000, "Utils Windows Acer", aviso, ToolTipIcon.Info);
        }
        catch (Exception e)
        {
            jogos.Stop(); // não repete o mesmo erro a cada 3 segundos
            icone.ShowBalloonTip(5000, "Ajuste para jogos desligado", e.Message, ToolTipIcon.Warning);
        }
    }

    public void Dispose()
    {
        jogos.Dispose();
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

static class AreasDeTrabalho
{
    const string Explorer = @"Software\Microsoft\Windows\CurrentVersion\Explorer";

    // Se a área existe, vai direto (TrocaDireta.cs). Se isso não funcionar neste Windows,
    // "aperta" Ctrl+Win+seta as vezes necessárias.
    // Se a área pedida ainda não existe, cria com Ctrl+Win+D.
    public static void IrPara(int destino, IntPtr janela)
    {
        int atual, total;
        Ler(out atual, out total);
        if (destino == atual) return;
        if (destino < total && TrocaDireta.IrPara(destino, janela)) return;

        int criar = Math.Max(0, destino - (total - 1));
        int passos = criar > 0 ? 0 : destino - atual;

        var teclas = new List<ushort>();
        for (int i = 0; i < criar; i++) teclas.Add(Teclado.D);
        for (int i = 0; i < Math.Abs(passos); i++) teclas.Add(passos > 0 ? Teclado.Direita : Teclado.Esquerda);
        Teclado.CtrlWin(teclas, janela);
    }

    // O Windows guarda no registro os ids (16 bytes cada) de todas as áreas e da atual.
    static void Ler(out int atual, out int total)
    {
        atual = 0;
        total = 1;
        using (var k = Registry.CurrentUser.OpenSubKey(Explorer + @"\VirtualDesktops"))
        {
            if (k == null) return;
            var ids = k.GetValue("VirtualDesktopIDs") as byte[];
            var id = k.GetValue("CurrentVirtualDesktop") as byte[] ?? AtualWindows10();
            if (ids == null || ids.Length < 16) return;
            total = ids.Length / 16;
            if (id == null || id.Length != 16) return;

            var procurado = new Guid(id);
            for (int i = 0; i < total; i++)
            {
                var b = new byte[16];
                Array.Copy(ids, i * 16, b, 0, 16);
                if (new Guid(b) == procurado) { atual = i; return; }
            }
        }
    }

    static byte[] AtualWindows10()
    {
        int sessao = Process.GetCurrentProcess().SessionId;
        using (var k = Registry.CurrentUser.OpenSubKey(Explorer + @"\SessionInfo\" + sessao + @"\VirtualDesktops"))
            return k == null ? null : k.GetValue("CurrentVirtualDesktop") as byte[];
    }
}

static class Teclado
{
    public const ushort Esquerda = 0x25, Direita = 0x27, D = 0x44;
    const ushort Ctrl = 0xA2, Win = 0x5B, AltEsq = 0xA4, AltDir = 0xA5, F24 = 0x87;
    const uint ESTENDIDA = 1, SOLTAR = 2;

    public static void CtrlWin(List<ushort> teclas, IntPtr janela)
    {
        // O Windows ignora teclas simuladas quando a janela ativa roda como administrador.
        // Nesse caso, nossa janela invisível assume o foco antes.
        if (!SimulacaoFunciona()) SetForegroundWindow(janela);

        var e = new List<INPUT>();
        bool altEsq = GetAsyncKeyState(AltEsq) < 0, altDir = GetAsyncKeyState(AltDir) < 0;

        // O Alt ainda está apertado: solta, senão viraria Ctrl+Win+Alt+seta.
        // O Ctrl vem antes para o Alt não abrir o menu da janela ativa.
        e.Add(Tecla(Ctrl, false));
        if (altEsq) e.Add(Tecla(AltEsq, true));
        if (altDir) e.Add(Tecla(AltDir, true));
        e.Add(Tecla(Win, false));
        foreach (var t in teclas)
        {
            e.Add(Tecla(t, false));
            e.Add(Tecla(t, true));
        }
        e.Add(Tecla(Win, true));

        // Aperta o Alt de volta, para dar Alt+1, Alt+2... sem soltar a tecla.
        if (altEsq) e.Add(Tecla(AltEsq, false));
        if (altDir) e.Add(Tecla(AltDir, false));
        e.Add(Tecla(Ctrl, true));

        Enviar(e.ToArray());
    }

    // Testa com F24, uma tecla que quase nenhum programa usa.
    static bool SimulacaoFunciona()
    {
        Enviar(Tecla(F24, false));
        bool visto = GetAsyncKeyState(F24) < 0;
        Enviar(Tecla(F24, true));
        return visto;
    }

    static void Enviar(params INPUT[] entradas)
    {
        SendInput((uint)entradas.Length, entradas, Marshal.SizeOf(typeof(INPUT)));
    }

    static INPUT Tecla(ushort vk, bool soltar)
    {
        bool estendida = vk == Esquerda || vk == Direita || vk == Win || vk == AltDir;
        var i = new INPUT { tipo = 1 };
        i.u.tecla.vk = vk;
        i.u.tecla.flags = (estendida ? ESTENDIDA : 0) | (soltar ? SOLTAR : 0);
        return i;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct INPUT { public uint tipo; public UNIAO u; }

    // O campo do mouse não é usado, mas define o tamanho que o Windows exige.
    [StructLayout(LayoutKind.Explicit)]
    struct UNIAO
    {
        [FieldOffset(0)] public MOUSEINPUT mouse;
        [FieldOffset(0)] public KEYBDINPUT tecla;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MOUSEINPUT { public int x, y; public uint dados, flags, tempo; public IntPtr extra; }

    [StructLayout(LayoutKind.Sequential)]
    struct KEYBDINPUT { public ushort vk, scan; public uint flags, tempo; public IntPtr extra; }

    [DllImport("user32.dll")] static extern uint SendInput(uint n, INPUT[] entradas, int tamanho);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
}
