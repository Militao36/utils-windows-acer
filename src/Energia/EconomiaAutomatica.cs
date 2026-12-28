using System;

// Liga o modo Economia ao sair da tomada e desfaz ao voltar.
static class EconomiaAutomatica
{
    public static bool Ligada
    {
        get { return Preferencias.Ler("EconomiaAutomatica", 1) != 0; }
        set { Preferencias.Gravar("EconomiaAutomatica", value ? 1 : 0); }
    }

    // Taxa da tela antes da troca automática. 0 = o modo atual foi escolha do usuário, então
    // não é desfeito. Fica no registro para valer mesmo se o PC for desligado na bateria.
    static int HzAnterior
    {
        get { return Preferencias.Ler("HzAnterior", 0); }
        set { Preferencias.Gravar("HzAnterior", value); }
    }

    public static void EsquecerTroca() { HzAnterior = 0; }

    // Devolve o aviso para mostrar ao usuário, ou null se não mudou nada.
    public static string Ajustar(bool naBateria, string tela)
    {
        int anterior = HzAnterior;
        if (naBateria)
        {
            if (!Ligada || anterior != 0 || PreferenciaECores.Ligada()) return null;
            int menor = TaxaDaTela.Menor(tela);
            HzAnterior = Math.Max(1, TaxaDaTela.Ler(tela));
            PreferenciaECores.Definir(true);
            TaxaDaTela.Definir(tela, menor);
            return "Fora da tomada: modo Economia ligado (" + menor + " Hz e E-cores).";
        }
        if (anterior == 0) return null;
        HzAnterior = 0;
        PreferenciaECores.Definir(false);
        if (TaxaDaTela.Disponiveis(tela).Contains(anterior)) TaxaDaTela.Definir(tela, anterior);
        return "Na tomada: modo Normal de volta (" + TaxaDaTela.Ler(tela) + " Hz).";
    }
}
