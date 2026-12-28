// Vai direto para uma área de trabalho, sem passar pelas do meio.
// Usa uma interface interna do Windows 11, não documentada pela Microsoft. Se uma
// atualização mudar essa interface, IrPara devolve false e o programa volta a usar Ctrl+Win+seta.
using System;
using System.Runtime.InteropServices;

static class TrocaDireta
{
    static readonly Guid ClsidShell = new Guid("C2F03A33-21F5-47FA-B4BB-156362A2F239");
    static readonly Guid ClsidGerenteInterno = new Guid("C5E0CDCA-7B6E-41B2-9FC4-D93975CC467B");
    static readonly Guid ClsidGerentePublico = new Guid("AA509086-5CA9-4C25-8F95-589D3C07B48A");

    public static bool IrPara(int destino, IntPtr janela)
    {
        try
        {
            var shell = (IServicos)Activator.CreateInstance(Type.GetTypeFromCLSID(ClsidShell));
            Guid servico = ClsidGerenteInterno, iid = typeof(IGerenteInterno).GUID;
            object obj;
            shell.QueryService(ref servico, ref iid, out obj);
            var gerente = (IGerenteInterno)obj;

            ILista areas;
            gerente.GetDesktops(out areas);
            Guid iidArea = typeof(IArea).GUID;
            object area;
            areas.GetAt(destino, ref iidArea, out area);

            // Tira o foco da janela atual; senão ela continuaria recebendo o teclado
            // depois da troca.
            SetForegroundWindow(janela);
            gerente.SwitchDesktop((IArea)area);
        }
        catch (Exception) { return false; }

        try { FocarJanelaDaFrente(janela); }
        catch (Exception) { } // a troca já aconteceu; só o foco falhou
        return true;
    }

    // EnumWindows vai da janela da frente para a de trás: foca a primeira que serve.
    static void FocarJanelaDaFrente(IntPtr janela)
    {
        var gerente = (IGerentePublico)Activator.CreateInstance(Type.GetTypeFromCLSID(ClsidGerentePublico));
        IntPtr alvo = GetShellWindow(); // área vazia: foca o papel de parede
        EnumWindows(delegate(IntPtr h, IntPtr p)
        {
            const int Topo = 0x8, Ferramenta = 0x80, NaoAtiva = 0x8000000;
            if (h == janela || h == GetShellWindow() || !IsWindowVisible(h) || IsIconic(h)) return true;
            if (GetWindowTextLength(h) == 0) return true;
            if ((GetWindowLong(h, -20) & (Topo | Ferramenta | NaoAtiva)) != 0) return true;
            bool nesta;
            if (gerente.IsWindowOnCurrentVirtualDesktop(h, out nesta) != 0 || !nesta) return true;
            int oculta; // 1 ou 2 = escondida pelo próprio programa ou pelo Windows
            if (DwmGetWindowAttribute(h, 14, out oculta, 4) == 0 && (oculta & 1) != 0) return true;
            Guid id;
            if (gerente.GetWindowDesktopId(h, out id) != 0 || id == Guid.Empty) return true;
            alvo = h;
            return false;
        }, IntPtr.Zero);
        SetForegroundWindow(alvo);
    }

    // A ordem dos métodos abaixo é obrigatória: é assim que o COM encontra cada um.
    [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IServicos
    {
        void QueryService(ref Guid servico, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object obj);
    }

    [ComImport, Guid("92CA9DCD-5622-4BBA-A805-5E9F541BD8C9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ILista
    {
        void GetCount(out int n);
        void GetAt(int i, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object obj);
    }

    [ComImport, Guid("3F07F4BE-B107-441A-AF0F-39D82529072C"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IArea { }

    [ComImport, Guid("53F5CA0B-158F-4124-900C-057158060B27"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IGerenteInterno
    {
        void GetCount(out int n);
        void NaoUsado1();
        void NaoUsado2();
        void GetCurrentDesktop(out IArea area);
        void GetDesktops(out ILista areas);
        void NaoUsado3();
        void SwitchDesktop(IArea area);
    }

    [ComImport, Guid("A5CD92FF-29BE-454C-8D04-D82879FB3F1B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IGerentePublico
    {
        [PreserveSig] int IsWindowOnCurrentVirtualDesktop(IntPtr h, [MarshalAs(UnmanagedType.Bool)] out bool nesta);
        [PreserveSig] int GetWindowDesktopId(IntPtr h, out Guid id);
    }

    delegate bool PorJanela(IntPtr h, IntPtr p);
    [DllImport("user32.dll")] static extern bool EnumWindows(PorJanela f, IntPtr p);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr h);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n);
}
