using System;
using System.Runtime.InteropServices;

// Limite de clock do plano de energia ativo, na tomada e na bateria. 0 = sem limite.
static class LimiteDeClock
{
    static Guid processador = new Guid("54533251-82be-4824-96c1-47b60b740d00");
    static Guid maximoE = new Guid("75b0ae3f-bce0-45a7-8c89-c9611c25e100"); // PROCFREQMAX
    static Guid maximoP = new Guid("75b0ae3f-bce0-45a7-8c89-c9611c25e101"); // PROCFREQMAX1

    public static uint Ler()
    {
        Guid plano = PlanoDeEnergia.Ativo();
        uint valor;
        Verificar(PowerReadACValueIndex(IntPtr.Zero, ref plano, ref processador, ref maximoP, out valor));
        return valor;
    }

    public static void Definir(uint mhz)
    {
        Guid plano = PlanoDeEnergia.Ativo();
        Gravar(plano, maximoE, mhz);
        Gravar(plano, maximoP, mhz);
        Verificar(PowerSetActiveScheme(IntPtr.Zero, ref plano)); // aplica na hora
    }

    static void Gravar(Guid plano, Guid ajuste, uint mhz)
    {
        Verificar(PowerWriteACValueIndex(IntPtr.Zero, ref plano, ref processador, ref ajuste, mhz));
        Verificar(PowerWriteDCValueIndex(IntPtr.Zero, ref plano, ref processador, ref ajuste, mhz));
    }

    static void Verificar(uint erro) { PlanoDeEnergia.Verificar(erro); }

    [DllImport("powrprof.dll")] static extern uint PowerSetActiveScheme(IntPtr raiz, ref Guid plano);
    [DllImport("powrprof.dll")] static extern uint PowerReadACValueIndex(IntPtr raiz, ref Guid plano, ref Guid grupo, ref Guid ajuste, out uint valor);
    [DllImport("powrprof.dll")] static extern uint PowerWriteACValueIndex(IntPtr raiz, ref Guid plano, ref Guid grupo, ref Guid ajuste, uint valor);
    [DllImport("powrprof.dll")] static extern uint PowerWriteDCValueIndex(IntPtr raiz, ref Guid plano, ref Guid grupo, ref Guid ajuste, uint valor);
}
