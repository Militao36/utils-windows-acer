// Decide a velocidade da ventoinha: a temperatura define uma meta em RPM, por retas entre pontos, e a
// porcentagem é corrigida aos poucos até o RPM medido chegar nela.
using System;

class CurvaVentoinha
{
    // Abaixo do primeiro ponto (ou de Desliga, depois de assumir) quem controla é a Acer.
    class Perfil { public int Desliga; public int[] Graus, Rpm; public int Liga { get { return Graus[0]; } } }
    // Bem de leve de 70 a 75 °C, só para segurar a temperatura, sem degrau ao passar de 75, e 20 a 30% acima do automático da Acer perto de 90 °C.
    static readonly Perfil Tomada = new Perfil { Desliga = 66, Graus = new[] { 70, 75, 80, 85, 100 }, Rpm = new[] { 3700, 3850, 4300, 4950, 6200 } };
    // Prioriza silêncio e bateria: só ajuda quando esquenta de verdade.
    static readonly Perfil Bateria = new Perfil { Desliga = 74, Graus = new[] { 80, 100 }, Rpm = new[] { 3700, 5500 } };

    const int Menor = 10, Maior = 100;            // limites da porcentagem
    const int RpmEmZero = 3320, RpmPorPonto = 41; // medido neste notebook: 30% = 4545 RPM, 60% = 5769 RPM
    const int Folga = 150;                        // RPM de diferença que não vale corrigir
    const int Espera = 3;                         // segundos entre correções: a ventoinha demora a reagir
    int atual, segundos, semGiro;
    double media; // temperatura suavizada: 1 °C para lá e para cá não muda a ventoinha
    bool desistiu, naBateria;

    static Perfil Escolher(bool bateria) { return bateria ? Bateria : Tomada; }

    public static int Inicio(bool bateria) { return Escolher(bateria).Liga; }

    public static int MetaRpm(int temperatura, bool bateria)
    {
        var p = Escolher(bateria);
        int ultimo = p.Graus.Length - 1;
        if (temperatura <= p.Graus[0]) return p.Rpm[0];
        if (temperatura >= p.Graus[ultimo]) return p.Rpm[ultimo];
        int i = 1;
        while (temperatura > p.Graus[i]) i++;
        return p.Rpm[i - 1] + (p.Rpm[i] - p.Rpm[i - 1]) * (temperatura - p.Graus[i - 1]) / (p.Graus[i] - p.Graus[i - 1]);
    }

    // Chamar 1 vez por segundo. Devolve a velocidade em %, ou 0 para deixar com a Acer.
    public int Proxima(int temperatura, int rpm, bool bateria)
    {
        var p = Escolher(bateria);
        if (rpm > 0) { semGiro = 0; desistiu = false; }
        if (temperatura <= 0 || desistiu) return atual = 0; // sem leitura: não arrisca

        bool trocou = bateria != naBateria;
        naBateria = bateria;
        if (trocou && temperatura < p.Liga) return atual = 0; // a outra curva ainda não assumiria

        if (atual == 0)
        {
            if (temperatura < p.Liga) return 0;
            media = temperatura;
            segundos = semGiro = 0;
            return atual = Math.Max(Menor, Math.Min(60, (rpm - RpmEmZero) / RpmPorPonto)); // parte da rotação atual
        }
        if (temperatura < p.Desliga) return atual = 0;
        media += (temperatura - media) * 0.2;
        if (rpm <= 0)
        {
            desistiu = ++semGiro > 10; // 10 s sem girar: devolve à Acer
            return atual = desistiu ? 0 : atual;
        }

        if (++segundos < Espera) return atual;
        segundos = 0;
        int falta = MetaRpm((int)Math.Round(media), bateria) - rpm;
        if (Math.Abs(falta) <= Folga) return atual;
        int passo = (int)Math.Round(falta * 0.5 / RpmPorPonto);
        if (passo == 0) passo = Math.Sign(falta);
        // Devagar enquanto está morno, para não dar um salto de barulho; rápido só se esquentar mesmo.
        passo = Math.Max(-3, Math.Min(media < 85 ? 2 : 8, passo));
        return atual = Math.Max(Menor, Math.Min(Maior, atual + passo));
    }

    public void Zerar() { atual = 0; }
}
