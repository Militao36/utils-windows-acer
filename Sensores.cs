// Temperaturas: processador e ventoinhas pelo sensor da Acer, placa de vídeo pela NVIDIA.
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

// Uma segunda cópia do programa cuida do firmware da Acer e conversa por um pipe: manda os números
// e recebe só "1" ou "0" (controlar a ventoinha ou não). Separada, ela percebe se o programa
// fechar ou travar e devolve a ventoinha à Acer.
class SensorAcer : IDisposable
{
    public const string Argumento = "/sensor";
    const int SemContato = 10; // segundos sem notícia do programa até devolver a ventoinha à Acer

    public int Temperatura, VentoinhaCpu, VentoinhaGpu; // 0 = sem leitura
    public int Velocidade;                              // % aplicado; 0 = automático da Acer; -1 = recusado
    public volatile bool ControlarVentoinha;
    public volatile string Erro;
    public volatile bool Ligado;
    NamedPipeServerStream pipe;
    volatile bool fechado;

    public void Ligar()
    {
        if (Ligado) return;
        Ligado = true;
        Erro = null;
        new Thread(Receber) { IsBackground = true }.Start();
    }

    void Receber()
    {
        try
        {
            string nome = "UtilsWindowsAcer_" + Guid.NewGuid().ToString("N");
            using (pipe = new NamedPipeServerStream(nome, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous))
            {
                Process.Start(new ProcessStartInfo(Application.ExecutablePath, Argumento + " " + nome) { UseShellExecute = false }).Dispose();
                var espera = pipe.BeginWaitForConnection(null, null);
                if (!espera.AsyncWaitHandle.WaitOne(15000)) throw new TimeoutException("O leitor de temperatura não respondeu.");
                pipe.EndWaitForConnection(espera);
                Conversar(pipe);
            }
        }
        catch (Exception e) { Erro = e.Message; }
        Temperatura = VentoinhaCpu = VentoinhaGpu = Velocidade = 0;
        ControlarVentoinha = false;
        Ligado = false;
    }

    internal void Conversar(NamedPipeServerStream canal)
    {
        new Thread(() =>
        {
            try
            {
                while (!fechado && canal.IsConnected)
                {
                    var aviso = new[] { (byte)(ControlarVentoinha ? '1' : '0') };
                    canal.Write(aviso, 0, 1);
                    Thread.Sleep(500);
                }
            }
            catch (Exception) { } // desconectou: quem lê abaixo também percebe
        }) { IsBackground = true }.Start();

        using (var leitor = new StreamReader(canal))
        {
            string linha;
            while (!fechado && (linha = leitor.ReadLine()) != null)
            {
                if (linha.StartsWith("erro:")) { Erro = linha.Substring(5); break; }
                var v = linha.Split(' ');
                Temperatura = int.Parse(v[0]);
                VentoinhaCpu = int.Parse(v[1]);
                VentoinhaGpu = int.Parse(v[2]);
                Velocidade = int.Parse(v[3]);
            }
        }
        if (Erro == null) Erro = "O leitor de temperatura foi fechado.";
    }

    public void Dispose()
    {
        fechado = true;
        var p = pipe;
        if (p != null) p.Dispose();
    }

    // Daqui para baixo roda no processo auxiliar.
    public static void Enviar(string nome)
    {
        try
        {
            using (var canal = new NamedPipeClientStream(".", nome, PipeDirection.InOut, PipeOptions.Asynchronous))
            {
                canal.Connect(5000);
                using (var texto = new StreamWriter(canal) { AutoFlush = true })
                {
                    try { using (var acer = new Acer()) Trabalhar(acer, canal, texto); }
                    catch (ManagementException e) { texto.WriteLine("erro:" + e.Message.Trim()); }
                    catch (InvalidOperationException e) { texto.WriteLine("erro:" + e.Message); }
                }
            }
        }
        catch (IOException) { }      // o programa foi fechado
        catch (TimeoutException) { }
        catch (ObjectDisposedException) { }
    }

    static void Trabalhar(Acer acer, Stream canal, StreamWriter texto)
    {
        int pedido = 0;
        long contato = Stopwatch.GetTimestamp();
        new Thread(() =>
        {
            try
            {
                int b;
                while ((b = canal.ReadByte()) >= 0)
                {
                    Interlocked.Exchange(ref pedido, b == '1' ? 1 : 0);
                    Interlocked.Exchange(ref contato, Stopwatch.GetTimestamp());
                }
            }
            catch (Exception) { }
            Interlocked.Exchange(ref pedido, 0);
        }) { IsBackground = true }.Start();

        var curva = new CurvaVentoinha();
        bool suportado = Acer.ModeloSuportado(), assumiu = false, recusou = false;
        int aplicada = 0, desdeEnvio = 0;
        try
        {
            while (true)
            {
                int cpu = acer.Ler(Acer.TempCpu), gpu = acer.Ler(Acer.TempGpu), rpm = acer.Ler(Acer.RpmCpu);
                double silencio = (Stopwatch.GetTimestamp() - Interlocked.Read(ref contato)) / (double)Stopwatch.Frequency;
                bool controlar = Interlocked.CompareExchange(ref pedido, 0, 0) == 1 && silencio < SemContato;
                if (!controlar) { curva.Zerar(); recusou = false; }

                // As duas ventoinhas esfriam o mesmo conjunto: vale a peça mais quente.
                int nova = controlar && suportado && !recusou && cpu > 0 ? curva.Proxima(Math.Max(cpu, gpu), rpm, Bateria.EmUso()) : 0;
                desdeEnvio++;
                // Repete a cada 5 s porque o PredatorSense pode mudar a ventoinha por conta própria.
                if (nova > 0 && (nova != aplicada || desdeEnvio >= 5))
                {
                    assumiu = true;
                    desdeEnvio = 0;
                    if (!acer.Velocidade(nova)) { recusou = true; nova = 0; }
                }
                if (nova == 0 && assumiu) assumiu = !acer.VoltarAoAutomatico(); // se falhar, tenta de novo
                aplicada = nova;

                int situacao = controlar && (!suportado || recusou) ? -1 : aplicada;
                texto.WriteLine(cpu + " " + rpm + " " + acer.Ler(Acer.RpmGpu) + " " + situacao);
                Thread.Sleep(1000);
            }
        }
        finally { if (assumiu) acer.VoltarAoAutomatico(); }
    }
}

static class PlacaDeVideo
{
    static IntPtr placa;
    static bool tentou;

    public static bool Ler(out uint temperatura, out uint mhz)
    {
        temperatura = mhz = 0;
        try
        {
            if (!tentou)
            {
                tentou = true;
                if (nvmlInit_v2() != 0 || nvmlDeviceGetHandleByIndex_v2(0, out placa) != 0) placa = IntPtr.Zero;
            }
            return placa != IntPtr.Zero && nvmlDeviceGetTemperature(placa, 0, out temperatura) == 0
                && nvmlDeviceGetClockInfo(placa, 0, out mhz) == 0;
        }
        catch (DllNotFoundException) { return false; } // sem placa NVIDIA
    }

    [DllImport("nvml.dll")] static extern int nvmlInit_v2();
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr placa);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetTemperature(IntPtr placa, int sensor, out uint valor);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetClockInfo(IntPtr placa, int tipo, out uint valor);
}
