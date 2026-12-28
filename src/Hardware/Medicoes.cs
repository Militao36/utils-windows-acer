// Lê processador, memória e placa de vídeo uma vez por segundo, fora da thread da janela: a placa
// pode levar meio segundo para responder quando está dormindo, e isso travaria a tela.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;

// Uma leitura completa. Não muda depois de criada, então pode ser usada em qualquer thread.
class Leitura
{
    public List<Nucleo> Nucleos = [];
    public double WattsCpu;          // 0 = o Windows não informa
    public PlacaDeVideo.Estado Video;
    public Memoria.Estado Ram;

    public double UsoTotal => Nucleos.Count == 0 ? 0 : Nucleos.Average(n => n.Uso);

    // Média pesada pelo uso: núcleo parado não puxa o número para baixo.
    public double Mhz(bool desempenho)
    {
        double soma = 0, peso = 0;
        foreach (var n in Nucleos)
            if (n.Desempenho == desempenho && n.Mhz > 0) { soma += n.Mhz * (n.Uso + 0.1); peso += n.Uso + 0.1; }
        return peso == 0 ? 0 : soma / peso;
    }
}

class Medicoes : IDisposable
{
    readonly LeitorDeClock leitor = new();
    volatile bool encerrar;

    // Sem tela e sem jogo não lê nada: consultar a placa de vídeo a impede de dormir e gasta bateria.
    public volatile bool TelaAberta, EmJogo;
    public event Action<Leitura> Nova; // chamado fora da thread da janela
    public bool Hibrido { get; }

    public Medicoes()
    {
        Hibrido = leitor.Hibrido;
        new Thread(Ler) { IsBackground = true }.Start();
    }

    void Ler()
    {
        bool parado = true;
        while (!encerrar)
        {
            if (!TelaAberta && !EmJogo) { parado = true; Thread.Sleep(200); continue; }
            var tempo = Stopwatch.StartNew();
            bool leu = leitor.Atualizar();
            // Os contadores dão a média desde a última leitura: a primeira depois da pausa não serve.
            if (leu && !parado)
                Nova?.Invoke(new Leitura
                {
                    Nucleos = [.. leitor.Nucleos.Select(n => new Nucleo { Indice = n.Indice, Fisico = n.Fisico, Desempenho = n.Desempenho, Mhz = n.Mhz, Uso = n.Uso })],
                    WattsCpu = leitor.Watts,
                    Video = PlacaDeVideo.Ler(),
                    Ram = Memoria.Ler()
                });
            if (leu) parado = false;
            while (!encerrar && tempo.ElapsedMilliseconds < 1000) Thread.Sleep(20);
        }
        leitor.Dispose();
    }

    public void Dispose() { encerrar = true; } // a thread termina a leitura em curso e libera o leitor
}
