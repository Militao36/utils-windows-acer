// Temperaturas: processador e ventoinhas pelo sensor da Acer, placa de vídeo pela NVIDIA.
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Management;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;

// O leitor (veja Instalacao.cs) cuida do firmware da Acer e conversa com a tela por um pipe: manda os
// números e recebe um byte por pedido:
//   0 a 3    perfil da ventoinha (PerfilVentoinha), repetido o tempo todo como sinal de vida
//   a a e    modo de energia, pela posição em Modos
//   L ou D   liga ou desliga o limite de carga de 80%
// Separado, ele percebe se o programa fechar ou travar e devolve a ventoinha à Acer.
//
// Qualquer programa do usuário pode se conectar a ele. Por isso só aceite escolhas de uma lista
// fixa, nunca velocidade, caminho ou comando: quem decide a ventoinha é a curva, aqui dentro.
class SensorAcer : IDisposable
{
    public const string Argumento = "/sensor";
    const string Canal = "UtilsWindowsAcer_Sensor";
    const int SemContato = 10; // segundos sem notícia do programa até devolver a ventoinha à Acer
    const int EntreLeiturasDaBateria = 30; // segundos
    // Valores do firmware: Silencioso, Equilibrado, Desempenho, Turbo e Eco.
    public static readonly int[] Modos = [0, 1, 4, 5, 6];
    const int EsperaEnvio = 5; // segundos até desistir de quem não lê as respostas

    public int Temperatura, VentoinhaCpu, VentoinhaGpu; // 0 = sem leitura
    public int Velocidade;                              // % aplicado; 0 = automático da Acer; -1 = recusado
    public int Video;                                   // temperatura da placa de vídeo, pela Acer
    public int Modo = -1, LimiteDaBateria = -1;         // -1 = este notebook não tem
    public volatile PerfilVentoinha Perfil;             // escolha do usuário; vale também ao reconectar
    readonly ConcurrentQueue<byte> pedidos = new();
    public volatile string Erro;
    public volatile bool Ligado;
    NamedPipeClientStream pipe;
    volatile bool fechado;

    public bool ControlarVentoinha => Perfil != PerfilVentoinha.Acer;

    public void PedirModo(int modo) { pedidos.Enqueue((byte)('a' + Array.IndexOf(Modos, modo))); }
    public void PedirLimiteDaBateria(bool ligar) { pedidos.Enqueue((byte)(ligar ? 'L' : 'D')); }

    public void Ligar()
    {
        if (Ligado || fechado) return;
        Ligado = true;
        Erro = null;
        new Thread(Receber) { IsBackground = true }.Start();
    }

    void Receber()
    {
        try
        {
            if (!Instalacao.Existe) throw new InvalidOperationException("O leitor do sensor não está instalado.");
            using (pipe = new NamedPipeClientStream(".", Canal, PipeDirection.InOut, PipeOptions.Asynchronous))
            {
                try { pipe.Connect(15000); }
                catch (TimeoutException) { throw new TimeoutException("O leitor de temperatura não respondeu."); }
                Conversar(pipe);
            }
        }
        catch (Exception e) { Erro = e.Message; }
        Temperatura = VentoinhaCpu = VentoinhaGpu = Velocidade = Video = 0;
        Modo = LimiteDaBateria = -1;
        while (pedidos.TryDequeue(out _)) { } // um pedido antigo não deve valer ao reconectar
        Ligado = false;
    }

    internal void Conversar(PipeStream canal)
    {
        new Thread(() =>
        {
            try
            {
                while (!fechado && canal.IsConnected)
                {
                    canal.WriteByte((byte)('0' + (int)Perfil));
                    while (pedidos.TryDequeue(out byte pedido)) canal.WriteByte(pedido);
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
                if (v.Length < 7) continue; // leitor de uma versão anterior
                Video = int.Parse(v[4]);
                Modo = int.Parse(v[5]);
                LimiteDaBateria = int.Parse(v[6]);
            }
        }
        if (Erro == null) Erro = "O leitor de temperatura foi fechado.";
    }

    public void Dispose()
    {
        fechado = true;
        var p = pipe;
        p?.Dispose();
    }

    // Daqui para baixo roda no leitor, como SYSTEM. Fica parado até a tela se conectar.
    public static void Atender()
    {
        // Só quem está usando o PC. Read e Write não permitem criar outro pipe com este nome.
        var permissoes = new PipeSecurity();
        permissoes.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.InteractiveSid, null), PipeAccessRights.ReadWrite, AccessControlType.Allow));
        permissoes.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
        while (true)
        {
            try
            {
                using var canal = new NamedPipeServerStream(Canal, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 1024, 1024, permissoes);
                canal.WaitForConnection();
                try { using var acer = new Acer(); Trabalhar(acer, canal); }
                catch (Exception e) when (e is ManagementException or InvalidOperationException)
                {
                    Escrever(canal, $"erro:{e.Message.Trim()}");
                    Thread.Sleep(1000); // fechar já descartaria a mensagem
                }
            }
            catch (Exception) { Thread.Sleep(1000); } // a tela fechou: espera a próxima
        }
    }

    // Com limite de tempo: quem conecta e não lê travaria a ventoinha na última velocidade.
    static void Escrever(Stream canal, string linha)
    {
        var b = Encoding.UTF8.GetBytes(linha + "\n");
        var envio = canal.BeginWrite(b, 0, b.Length, null, null);
        if (!envio.AsyncWaitHandle.WaitOne(EsperaEnvio * 1000)) throw new TimeoutException();
        canal.EndWrite(envio);
    }

    static void DevolverVentoinha(Acer acer)
    {
        for (int i = 0; i < 5; i++)
        {
            try { if (acer.VoltarAoAutomatico()) return; }
            catch (ManagementException) { }
            Thread.Sleep(500);
        }
    }

    static void Trabalhar(Acer acer, Stream canal)
    {
        int pedido = 0, modoPedido = -1, bateriaPedida = -1;
        long contato = Stopwatch.GetTimestamp();
        new Thread(() =>
        {
            try
            {
                int b;
                while ((b = canal.ReadByte()) >= 0)
                {
                    if (b is >= '0' and <= '3')
                    {
                        Interlocked.Exchange(ref pedido, b - '0');
                        Interlocked.Exchange(ref contato, Stopwatch.GetTimestamp());
                    }
                    else if (b >= 'a' && b < 'a' + Modos.Length) Interlocked.Exchange(ref modoPedido, Modos[b - 'a']);
                    else if (b is 'L' or 'D') Interlocked.Exchange(ref bateriaPedida, b == 'L' ? 1 : 0);
                }
            }
            catch (Exception) { }
            Interlocked.Exchange(ref pedido, 0);
        }) { IsBackground = true }.Start();

        var curva = new CurvaVentoinha();
        bool suportado = Modelo.ControlaVentoinha, assumiu = false, recusou = false;
        int aplicada = 0, desdeEnvio = 0, desdeBateria = EntreLeiturasDaBateria, limite = -1;
        try
        {
            while (true)
            {
                int cpu = Temperatura(acer, Acer.TempCpu), gpu = Temperatura(acer, Acer.TempGpu), rpm = acer.Ler(Acer.RpmCpu);
                double silencio = (Stopwatch.GetTimestamp() - Interlocked.Read(ref contato)) / (double)Stopwatch.Frequency;
                var perfil = (PerfilVentoinha)Interlocked.CompareExchange(ref pedido, 0, 0);
                bool controlar = perfil != PerfilVentoinha.Acer && silencio < SemContato;
                if (!controlar) { curva.Zerar(); recusou = false; }

                // As duas ventoinhas esfriam o mesmo conjunto: vale a peça mais quente.
                int nova = controlar && suportado && !recusou && cpu > 0 ? curva.Proxima(Math.Max(cpu, gpu), rpm, Bateria.EmUso(), perfil) : 0;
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

                // Só muda o que o próprio firmware diz ter, e só se for diferente do atual.
                int modo = Modelo.TemModos ? acer.LerModo() : -1, novoModo = Interlocked.Exchange(ref modoPedido, -1);
                if (modo >= 0 && novoModo >= 0 && novoModo != modo) { acer.MudarModo(novoModo); modo = acer.LerModo(); }
                int novoLimite = Interlocked.Exchange(ref bateriaPedida, -1);
                if (limite >= 0 && novoLimite >= 0 && novoLimite != limite) { acer.LimitarBateria(novoLimite == 1); desdeBateria = EntreLeiturasDaBateria; }
                if (++desdeBateria > EntreLeiturasDaBateria) { limite = acer.LerLimiteDaBateria(); desdeBateria = 0; }

                int situacao = controlar && (!suportado || recusou) ? -1 : aplicada;
                Escrever(canal, $"{cpu} {rpm} {acer.Ler(Acer.RpmGpu)} {situacao} {gpu} {modo} {limite}");
                Thread.Sleep(1000);
            }
        }
        finally { if (assumiu) DevolverVentoinha(acer); }

        // Um valor impossível, em algum modelo diferente, conta como sem leitura.
        static int Temperatura(Acer acer, uint sensor) => acer.Ler(sensor) is var t && t < 120 ? t : 0;
    }
}
