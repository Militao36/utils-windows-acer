using System;
using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.Win32;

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
