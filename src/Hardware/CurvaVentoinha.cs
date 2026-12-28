// Decide a velocidade da ventoinha conforme a temperatura, por retas entre pontos.
//
// No notebook medido a meta é em RPM, e a porcentagem é corrigida aos poucos até chegar nela.
// Nos outros não se sabe quantos RPM cada porcentagem dá: a meta é a própria porcentagem, e o
// RPM medido só serve para não ficar mais lento do que a Acer estava.
using System;

// Os números são os que a tela manda ao leitor e os gravados nas preferências.
enum PerfilVentoinha { Acer = 0, Equilibrado = 1, Silencioso = 2, Maximo = 3 }

class CurvaVentoinha
{
    // Abaixo do primeiro ponto (ou de Desliga, depois de assumir) quem controla é a Acer.
    class Perfil { public int Desliga; public int[] Graus, Metas; public int Liga => Graus[0]; }

    // Bem de leve de 70 a 75 °C, só para segurar a temperatura, sem degrau ao passar de 75, e 20 a 30% acima do automático da Acer perto de 90 °C.
    static readonly Perfil TomadaRpm = new() { Desliga = 66, Graus = [70, 75, 80, 85, 100], Metas = [3700, 3850, 4300, 4950, 6200] };
    // Prioriza silêncio e bateria: só ajuda quando esquenta de verdade.
    static readonly Perfil BateriaRpm = new() { Desliga = 74, Graus = [80, 100], Metas = [3700, 5500] };
    // Silencioso: entra mais tarde e sobe menos, mas chega ao mesmo máximo se esquentar de verdade.
    static readonly Perfil SilencioTomadaRpm = new() { Desliga = 76, Graus = [80, 90, 100], Metas = [3700, 4500, 6200] };
    static readonly Perfil SilencioBateriaRpm = new() { Desliga = 80, Graus = [85, 100], Metas = [3700, 5500] };
    // Em %. Nunca abaixo de 30%, para a ventoinha não parar, e no máximo já aos 95 °C.
    static readonly Perfil TomadaPorcento = new() { Desliga = 70, Graus = [75, 85, 95], Metas = [30, 55, 100] };
    static readonly Perfil BateriaPorcento = new() { Desliga = 76, Graus = [82, 95], Metas = [30, 100] };
    static readonly Perfil SilencioPorcento = new() { Desliga = 76, Graus = [82, 90, 95], Metas = [30, 60, 100] };
    static readonly Perfil SilencioBateriaPorcento = new() { Desliga = 80, Graus = [85, 95], Metas = [30, 100] };

    const int Menor = 10, Maior = 100;            // limites da porcentagem
    const int RpmEmZero = 3320, RpmPorPonto = 41; // medido no PHN16-72: 30% = 4545 RPM, 60% = 5769 RPM
    const int Folga = 150;                        // RPM de diferença que não vale corrigir
    const int Espera = 3;                         // segundos entre correções: a ventoinha demora a reagir
    const int EsperaTroca = 8;                    // segundos com a Acer ao trocar de perfil, para partir da rotação dela
    PerfilVentoinha perfil;
    int atual, segundos, semGiro, pausa;
    int rpmDaAcer, assumiuEm, piso;
    double media; // temperatura suavizada: 1 °C para lá e para cá não muda a ventoinha
    bool desistiu, naBateria;

    static Perfil Escolher(bool bateria, PerfilVentoinha perfil) => (perfil == PerfilVentoinha.Silencioso, Modelo.Testado) switch
    {
        (false, true) => bateria ? BateriaRpm : TomadaRpm,
        (false, false) => bateria ? BateriaPorcento : TomadaPorcento,
        (true, true) => bateria ? SilencioBateriaRpm : SilencioTomadaRpm,
        (true, false) => bateria ? SilencioBateriaPorcento : SilencioPorcento
    };

    public static int Inicio(bool bateria, PerfilVentoinha perfil) => Escolher(bateria, perfil).Liga;

    // Em RPM no notebook medido; em % nos outros.
    public static int Meta(int temperatura, bool bateria, PerfilVentoinha perfil)
    {
        var p = Escolher(bateria, perfil);
        if (temperatura <= p.Graus[0]) return p.Metas[0];
        if (temperatura >= p.Graus[p.Graus.Length - 1]) return p.Metas[p.Metas.Length - 1];
        int i = 1;
        while (temperatura > p.Graus[i]) i++;
        return p.Metas[i - 1] + (p.Metas[i] - p.Metas[i - 1]) * (temperatura - p.Graus[i - 1]) / (p.Graus[i] - p.Graus[i - 1]);
    }

    // Chamar 1 vez por segundo. Devolve a velocidade em %, ou 0 para deixar com a Acer.
    public int Proxima(int temperatura, int rpm, bool bateria, PerfilVentoinha novo)
    {
        if (novo != perfil)
        {
            pausa = atual > 0 ? EsperaTroca : 0;
            perfil = novo;
            atual = semGiro = 0;
        }
        var p = Escolher(bateria, perfil);
        if (rpm > 0) { semGiro = 0; desistiu = false; }
        if (temperatura <= 0 || desistiu) return atual = 0; // sem leitura: não arrisca

        if (perfil == PerfilVentoinha.Maximo)
        {
            if (rpm <= 0) desistiu = ++semGiro > 10;
            return atual = desistiu ? 0 : Maior;
        }
        if (pausa > 0) { pausa--; return atual = 0; }

        bool trocou = bateria != naBateria;
        naBateria = bateria;
        if (trocou && temperatura < p.Liga) return atual = 0; // a outra curva ainda não assumiria

        if (atual == 0)
        {
            if (temperatura < p.Liga) return 0;
            media = assumiuEm = temperatura;
            rpmDaAcer = rpm;
            segundos = semGiro = piso = 0;
            return atual = Modelo.Testado
                ? Math.Max(Menor, Math.Min(60, (rpm - RpmEmZero) / RpmPorPonto)) // parte da rotação atual
                : Meta(temperatura, bateria, perfil);
        }
        if (temperatura < p.Desliga) return atual = 0;
        media += (temperatura - media) * 0.2;
        if (rpm <= 0)
        {
            desistiu = ++semGiro > 10; // 10 s sem girar: devolve à Acer
            return atual = desistiu ? 0 : atual;
        }

        int meta = Meta((int)Math.Round(media), bateria, perfil);
        return atual = Modelo.Testado ? PorRpm(meta, rpm) : PorPorcento(meta, rpm);
    }

    int PorRpm(int meta, int rpm)
    {
        if (++segundos < Espera) return atual;
        segundos = 0;
        int falta = meta - rpm;
        if (Math.Abs(falta) <= Folga) return atual;
        int passo = (int)Math.Round(falta * 0.5 / RpmPorPonto);
        if (passo == 0) passo = Math.Sign(falta);
        // Devagar enquanto está morno, para não dar um salto de barulho; rápido só se esquentar mesmo.
        passo = Math.Max(-3, Math.Min(media < 85 ? 2 : 8, passo));
        return Math.Max(Menor, Math.Min(Maior, atual + passo));
    }

    int PorPorcento(int meta, int rpm)
    {
        if (media < assumiuEm - 4) piso = 0; // esfriou: a rotação da Acer daquele momento não vale mais
        else if (++segundos >= 2 * Espera)
        {
            segundos = 0;
            if (rpm < rpmDaAcer - Folga) piso = Math.Min(Maior, atual + 5);
        }
        return Math.Max(meta, piso);
    }

    public void Zerar() { atual = pausa = 0; perfil = PerfilVentoinha.Acer; }
}
