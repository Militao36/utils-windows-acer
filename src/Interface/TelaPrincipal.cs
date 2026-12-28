// Tela do programa. Este arquivo cuida das leituras e das ações; os outros, dos controles e do desenho.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

partial class TelaPrincipal : Form
{
    class Ponto { public double Mhz, Temp; public uint Limite; }

    // Médias de cada limite testado, só com o processador trabalhando.
    class Resultado { public int Segundos, SegundosTemp; public double Mhz, Uso, Temp, Maxima; }

    const int PontosNoGrafico = 180; // 1 por segundo
    const double UsoMinimo = 15;     // abaixo disso não entra na comparação
    const int EsperaAposTroca = 5;   // segundos ignorados depois de mudar o limite

    readonly LeitorDeClock leitor = new();
    readonly SensorAcer sensor = new();
    List<Nucleo> nucleos = []; // cópia da última leitura, só usada pela janela
    volatile bool encerrar;
    readonly List<Ponto> historico = [];
    readonly SortedDictionary<uint, Resultado> resultados = [];
    readonly Dictionary<uint, double> picos = []; // maior clock visto em cada limite

    uint limite;
    volatile uint gpuTemp, gpuMhz;
    double mhzP, mhzE, usoTotal;
    int maxima, desdeTroca, hz, menorHz, maiorHz;
    bool preferirE;
    string tela, bateria = "";

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        new Thread(Leituras) { IsBackground = true }.Start();

        // Já começa com a temperatura e a última escolha da ventoinha.
        sensor.Ligar();
        sensor.ControlarVentoinha = Modelo.ControlaVentoinha && Preferencias.Ler("Ventoinha", 0) != 0
            && (Modelo.Testado || Preferencias.Ler("VentoinhaAceita", 0) != 0);
        AtualizarBotoes();
    }

    // Roda fora da thread da janela: a placa de vídeo pode levar meio segundo para responder
    // quando está dormindo, e isso travava a tela.
    void Leituras()
    {
        while (!encerrar)
        {
            var tempo = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                if (leitor.Atualizar())
                {
                    var copia = leitor.Nucleos.Select(n => new Nucleo { Indice = n.Indice, Fisico = n.Fisico, Desempenho = n.Desempenho, Mhz = n.Mhz, Uso = n.Uso }).ToList();
                    BeginInvoke((Action)(() => { if (!encerrar) Atualizar(copia); }));
                }
            }
            catch (InvalidOperationException) { break; } // a janela foi fechada
            PlacaDeVideo.Ler(out uint graus, out uint mhz);
            gpuTemp = graus;
            gpuMhz = mhz;
            while (!encerrar && tempo.ElapsedMilliseconds < 1000) Thread.Sleep(20);
        }
        leitor.Dispose();
    }

    void Atualizar(List<Nucleo> leitura)
    {
        nucleos = leitura;
        LerEconomia();

        // Outro programa, ou a troca do plano de energia, pode ter mudado o limite.
        uint atual;
        try { atual = LimiteDeClock.Ler(); } catch (Exception) { atual = limite; }
        if (atual != limite) { limite = atual; desdeTroca = 0; }
        desdeTroca++;

        mhzP = Media(true);
        mhzE = Media(false);
        usoTotal = nucleos.Average(n => n.Uso);
        int temp = sensor.Temperatura;
        maxima = Math.Max(maxima, temp);

        historico.Add(new Ponto { Mhz = mhzP, Temp = temp, Limite = limite });
        if (historico.Count > PontosNoGrafico) historico.RemoveAt(0);

        // Núcleo quase parado fica de fora: o clock dele é medido em poucos instantes.
        if (desdeTroca > EsperaAposTroca)
            picos[limite] = Math.Max(Pico(limite), nucleos.Where(n => n.Uso >= 1).Select(n => n.Mhz).DefaultIfEmpty(0).Max());

        if (desdeTroca > EsperaAposTroca && usoTotal >= UsoMinimo)
        {
            if (!resultados.TryGetValue(limite, out Resultado r)) resultados[limite] = r = new Resultado();
            r.Segundos++;
            r.Mhz += (mhzP - r.Mhz) / r.Segundos;
            r.Uso += (usoTotal - r.Uso) / r.Segundos;
            if (temp > 0)
            {
                r.SegundosTemp++;
                r.Temp += (temp - r.Temp) / r.SegundosTemp;
                r.Maxima = Math.Max(r.Maxima, temp);
            }
        }
        AtualizarBotoes();
        Invalidate();
    }

    double Pico(uint mhz)
    {
        return picos.TryGetValue(mhz, out double v) ? v : 0;
    }

    // Média pesada pelo uso: núcleo parado não puxa o número para baixo.
    double Media(bool desempenho)
    {
        double soma = 0, peso = 0;
        foreach (var n in nucleos)
            if (n.Desempenho == desempenho && n.Mhz > 0) { soma += n.Mhz * (n.Uso + 0.1); peso += n.Uso + 0.1; }
        return peso == 0 ? 0 : soma / peso;
    }

    void Aplicar(uint mhz)
    {
        try
        {
            LimiteDeClock.Definir(mhz);
            limite = LimiteDeClock.Ler();
            desdeTroca = 0;
        }
        catch (Exception e) { MessageBox.Show(this, e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
        AtualizarBotoes();
        Invalidate();
    }

    void Modo(bool economizar)
    {
        Tentar(() =>
        {
            EconomiaAutomatica.EsquecerTroca(); // escolha manual: a troca automática não desfaz
            PreferenciaECores.Definir(economizar);
            TaxaDaTela.Definir(tela, economizar ? menorHz : maiorHz);
        });
    }

    void Tentar(Action acao)
    {
        try { acao(); }
        catch (Exception e) { MessageBox.Show(this, e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
        LerEconomia();
        AtualizarBotoes();
        Invalidate();
    }

    // Lê o estado real: a taxa e a política também podem mudar fora daqui.
    void LerEconomia()
    {
        string onde = Screen.FromControl(this).DeviceName;
        if (onde != tela)
        {
            tela = onde;
            maiorHz = TaxaDaTela.Maior(tela);
            menorHz = TaxaDaTela.Menor(tela);
        }
        hz = TaxaDaTela.Ler(tela);
        try { preferirE = PreferenciaECores.Ligada(); } catch (Win32Exception) { preferirE = false; }
        bateria = Bateria.Resumo();
    }

    void ControlarVentoinha(bool ligar)
    {
        if (ligar && !Modelo.Testado && Preferencias.Ler("VentoinhaAceita", 0) == 0)
        {
            if (MessageBox.Show(this, $"O {Modelo.Nome} aceita os mesmos comandos de ventoinha, mas este programa ainda não foi testado nele.\n\nFique de olho na temperatura nos primeiros minutos. Para desfazer, clique em Automática (Acer).\n\nLigar mesmo assim?",
                "Utils Windows Acer", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            Preferencias.Gravar("VentoinhaAceita", 1);
        }
        if (ligar) sensor.Ligar();
        sensor.ControlarVentoinha = ligar;
        Preferencias.Gravar("Ventoinha", ligar ? 1 : 0);
        AtualizarBotoes();
        Invalidate();
    }

    void TentarDeNovo()
    {
        if (!Instalacao.Existe && !Instalacao.Pedir(Instalacao.ArgumentoInstalar)) return;
        sensor.Ligar();
        AtualizarBotoes();
    }

    void ZerarMedidas()
    {
        resultados.Clear();
        picos.Clear();
        maxima = 0;
        Invalidate();
    }

    // Com o controle ligado, fechar só esconde a tela: a ventoinha depende do programa.
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing && sensor.ControlarVentoinha) { e.Cancel = true; Hide(); }
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool descartar)
    {
        if (descartar)
        {
            encerrar = true; // a outra thread termina a leitura em curso e libera o leitor
            sensor.Dispose();
            dica.Dispose();
            foreach (var f in new[] { pequena, normal, forte, grande }) f.Dispose();
            Icon = null; // o ícone é do programa principal
        }
        base.Dispose(descartar);
    }
}
