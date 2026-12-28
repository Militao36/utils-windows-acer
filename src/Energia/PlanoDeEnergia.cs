using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

static class PlanoDeEnergia
{
    public static Guid Ativo()
    {
        IntPtr p;
        Verificar(PowerGetActiveScheme(IntPtr.Zero, out p));
        try { return (Guid)Marshal.PtrToStructure(p, typeof(Guid)); }
        finally { LocalFree(p); }
    }

    public static void Verificar(uint erro) { if (erro != 0) throw new Win32Exception((int)erro); }

    [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr raiz, out IntPtr plano);
    [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
}
