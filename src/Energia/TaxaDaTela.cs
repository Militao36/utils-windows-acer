using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

// Taxa de atualização de uma tela (nome no formato \\.\DISPLAY1), sem mudar a resolução.
static class TaxaDaTela
{
    // Posições dos campos na estrutura DEVMODEW do Windows.
    const int Tamanho = 220, oTamanho = 68, oCampos = 72, oCores = 168, oLargura = 172, oAltura = 176, oModo = 180, oHz = 184;
    const int Atual = -1;

    public static int Ler(string tela)
    {
        var m = Modo(tela, Atual);
        return m == null ? 0 : BitConverter.ToInt32(m, oHz);
    }

    // Taxas disponíveis na resolução atual, da menor para a maior.
    public static List<int> Disponiveis(string tela)
    {
        var taxas = new SortedSet<int>();
        var atual = Modo(tela, Atual);
        byte[] m;
        for (int i = 0; atual != null && (m = Modo(tela, i)) != null; i++)
            if (Igual(m, atual)) taxas.Add(BitConverter.ToInt32(m, oHz));
        return new List<int>(taxas);
    }

    public static int Maior(string tela)
    {
        var taxas = Disponiveis(tela);
        return taxas.Count > 0 ? taxas[taxas.Count - 1] : 0;
    }

    // 60 Hz, ou a taxa mais próxima que a tela oferecer.
    public static int Menor(string tela)
    {
        int melhor = 0;
        foreach (int t in Disponiveis(tela))
            if (melhor == 0 || Math.Abs(t - 60) < Math.Abs(melhor - 60)) melhor = t;
        return melhor;
    }

    public static void Definir(string tela, int hz)
    {
        const int CampoHz = 0x400000, GravarEscolha = 1, SoTestar = 2;
        if (Ler(tela) == hz) return;
        var m = Modo(tela, Atual);
        if (m == null) throw new InvalidOperationException("Tela não encontrada.");
        BitConverter.GetBytes(hz).CopyTo(m, oHz);
        BitConverter.GetBytes(BitConverter.ToInt32(m, oCampos) | CampoHz).CopyTo(m, oCampos);
        if (ChangeDisplaySettingsEx(tela, m, IntPtr.Zero, SoTestar, IntPtr.Zero) != 0
            || ChangeDisplaySettingsEx(tela, m, IntPtr.Zero, GravarEscolha, IntPtr.Zero) != 0)
            throw new InvalidOperationException("O Windows não aceitou " + hz + " Hz nesta tela.");
    }

    static bool Igual(byte[] a, byte[] b)
    {
        foreach (int o in new[] { oCores, oLargura, oAltura, oModo })
            if (BitConverter.ToInt32(a, o) != BitConverter.ToInt32(b, o)) return false;
        return true;
    }

    static byte[] Modo(string tela, int i)
    {
        var m = new byte[Tamanho];
        BitConverter.GetBytes((short)Tamanho).CopyTo(m, oTamanho);
        return EnumDisplaySettings(tela, i, m) ? m : null;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "EnumDisplaySettingsW")] static extern bool EnumDisplaySettings(string tela, int i, [In, Out] byte[] modo);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "ChangeDisplaySettingsExW")] static extern int ChangeDisplaySettingsEx(string tela, byte[] modo, IntPtr h, int flags, IntPtr p);
}
