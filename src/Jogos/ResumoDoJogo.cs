using System;
using System.Diagnostics;

// Junta as leituras enquanto um jogo está aberto, para mostrar um resumo quando ele fecha.
class ResumoDoJogo(string jogo)
{
    const int Minimo = 60; // segundos: menos que isso é jogo que nem chegou a abrir

    // Médias ponderadas pelo tempo. Leitura ausente (0) não entra.
    class Medida
    {
        double soma, tempo;
        public double Maxima { get; private set; }
        public double Media => tempo > 0 ? soma / tempo : 0;

        public void Somar(double valor, double segundos)
        {
            if (valor <= 0) return;
            soma += valor * segundos;
            tempo += segundos;
            Maxima = Math.Max(Maxima, valor);
        }
    }

    public static ResumoDoJogo Ultimo; // só nesta execução do programa

    readonly object trava = new();
    readonly Stopwatch desdeLeitura = Stopwatch.StartNew();
    readonly Medida cpu = new(), video = new(), clock = new(), wattsCpu = new(), wattsVideo = new(), ram = new();
    double segundos;

    public string Jogo => jogo;
    public bool Vale => segundos >= Minimo;

    // Chamado pela thread das leituras.
    public void Somar(Leitura l, int temperatura)
    {
        lock (trava)
        {
            double s = Math.Min(5, desdeLeitura.Elapsed.TotalSeconds); // o PC pode ter dormido no meio
            desdeLeitura.Restart();
            segundos += s;
            cpu.Somar(temperatura, s);
            clock.Somar(l.Mhz(true) / 1000, s);
            wattsCpu.Somar(l.WattsCpu, s);
            video.Somar(l.Video.Temperatura, s);
            wattsVideo.Somar(l.Video.Watts, s);
            ram.Somar(l.Ram.Usada, s);
        }
    }

    public string Tempo
    {
        get
        {
            int minutos = (int)(segundos / 60);
            return minutos < 60 ? $"{minutos} min" : $"{minutos / 60} h {minutos % 60:00} min";
        }
    }

    // Nome e valor de cada linha da tela.
    public (string Nome, string Valor)[] Linhas()
    {
        lock (trava)
            return
            [
                ("Tempo", Tempo),
                ("Processador", Texto(cpu, "0", "°C")),
                ("Placa de vídeo", Texto(video, "0", "°C")),
                ("Clock", Texto(clock, "0.00", "GHz")),
                ("Consumo do processador", Texto(wattsCpu, "0", "W")),
                ("Consumo do vídeo", Texto(wattsVideo, "0", "W")),
                ("Memória RAM", Texto(ram, "0.0", "GB"))
            ];
    }

    public string Aviso()
    {
        lock (trava)
        {
            string t = $"{Tempo} de jogo.";
            if (cpu.Maxima > 0) t += $"\nProcessador: média {cpu.Media:0} °C, máxima {cpu.Maxima:0} °C.";
            if (video.Maxima > 0) t += $"\nVídeo: média {video.Media:0} °C, máxima {video.Maxima:0} °C.";
            return t;
        }
    }

    static string Texto(Medida m, string formato, string unidade) =>
        m.Maxima > 0 ? $"média {m.Media.ToString(formato)}  ·  máx. {m.Maxima.ToString(formato)} {unidade}" : "—";
}
