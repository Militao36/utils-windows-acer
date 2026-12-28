// Economia de bateria: preferência por E-cores, taxa de atualização da tela e consumo.
using System;
using System.Runtime.InteropServices;

// Vale só na bateria: na tomada o Windows continua escolhendo os núcleos sozinho.
static class PreferenciaECores
{
    const uint PreferirECores = 4, Automatico = 5;
    static Guid processador = new Guid("54533251-82be-4824-96c1-47b60b740d00");
    static Guid politica = new Guid("93b8b6dc-0698-4d1c-9ee4-0644e900c85d");      // SCHEDPOLICY
    static Guid politicaCurta = new Guid("bae08b81-2d5e-4688-ad6a-13243356654b"); // SHORTSCHEDPOLICY

    public static bool Ligada()
    {
        Guid plano = PlanoDeEnergia.Ativo();
        uint valor;
        PlanoDeEnergia.Verificar(PowerReadDCValueIndex(IntPtr.Zero, ref plano, ref processador, ref politica, out valor));
        return valor == PreferirECores;
    }

    public static void Definir(bool ligar)
    {
        Guid plano = PlanoDeEnergia.Ativo();
        uint valor = ligar ? PreferirECores : Automatico;
        PlanoDeEnergia.Verificar(PowerWriteDCValueIndex(IntPtr.Zero, ref plano, ref processador, ref politica, valor));
        PlanoDeEnergia.Verificar(PowerWriteDCValueIndex(IntPtr.Zero, ref plano, ref processador, ref politicaCurta, valor));
        PlanoDeEnergia.Verificar(PowerSetActiveScheme(IntPtr.Zero, ref plano));
    }

    [DllImport("powrprof.dll")] static extern uint PowerSetActiveScheme(IntPtr raiz, ref Guid plano);
    [DllImport("powrprof.dll")] static extern uint PowerReadDCValueIndex(IntPtr raiz, ref Guid plano, ref Guid grupo, ref Guid ajuste, out uint valor);
    [DllImport("powrprof.dll")] static extern uint PowerWriteDCValueIndex(IntPtr raiz, ref Guid plano, ref Guid grupo, ref Guid ajuste, uint valor);
}
