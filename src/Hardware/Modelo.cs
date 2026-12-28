using System;
using System.Linq;
using Microsoft.Win32;

// O que se sabe de cada notebook. Para liberar a ventoinha em outro, veja o CONTRIBUTING.md.
static class Modelo
{
    const string Medido = "Predator PHN16-72";

    // Aceitam os mesmos comandos de ventoinha. O AN515-58 e o ANV15-51 estão no driver acer-wmi do
    // Linux; o ANV15-41 foi confirmado pelo projeto linux-acer-nitro-fan-control.
    static readonly string[] MesmosComandos = ["Nitro AN515-58", "Nitro ANV15-51", "Nitro ANV15-41"];

    public static string Nome { get; internal set; } = LerNome();

    // Testado neste programa, com o RPM de cada velocidade medido.
    public static bool Testado => Nome == Medido;

    public static bool ControlaVentoinha => Testado || MesmosComandos.Contains(Nome);

    // O driver acer-wmi do Linux usa os modos de energia nestes. O ANV15-41 não está nele.
    public static bool TemModos => Testado || Nome is "Nitro AN515-58" or "Nitro ANV15-51";

    static string LerNome()
    {
        using var k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS");
        return Convert.ToString(k?.GetValue("SystemProductName")).Trim();
    }
}
