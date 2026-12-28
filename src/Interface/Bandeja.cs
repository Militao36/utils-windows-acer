using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Bandeja invisível: recebe os atalhos do Windows e mostra o ícone perto do relógio.
class Bandeja : NativeWindow, IDisposable
{
    const int QuantidadeAtalhos = 4; // aumente até 9 se quiser mais áreas
    const int WM_HOTKEY = 0x0312, WM_POWERBROADCAST = 0x0218, EnergiaMudou = 0x000A, WM_AJUSTAR = 0x8001;
    const uint MOD_ALT = 0x1, MOD_NOREPEAT = 0x4000;
    public static readonly int MsgAbrir = RegisterWindowMessage("UtilsWindowsAcer_Abrir");

    readonly NotifyIcon icone = new();
    readonly System.Windows.Forms.Timer jogos = new() { Interval = 3000 };
    TelaPrincipal monitor;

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
            icone.Icon = new Icon(ico, SystemInformation.SmallIconSize);
        icone.Text = $"Utils Windows Acer - Alt+1 a Alt+{QuantidadeAtalhos}";
        icone.ContextMenuStrip = menu;
        icone.DoubleClick += delegate { AbrirMonitor(); };
        icone.Visible = true;

        PostMessage(Handle, WM_AJUSTAR, IntPtr.Zero, IntPtr.Zero); // a energia pode ter mudado com o programa fechado

        var falhas = new List<string>();
        for (int n = 1; n <= QuantidadeAtalhos; n++)
            if (!RegisterHotKey(Handle, n, MOD_ALT | MOD_NOREPEAT, (uint)('0' + n)))
                falhas.Add($"Alt+{n}");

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
            try { monitor = new TelaPrincipal(icone.Icon); }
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
