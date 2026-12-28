using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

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
