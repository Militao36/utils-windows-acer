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

    readonly SensorAcer sensor;     // estes dois são do programa principal e continuam com a tela fechada
    readonly Medicoes medicoes;
    Leitura leitura = new();        // a última
    List<Nucleo> nucleos => leitura.Nucleos;
    volatile bool encerrar;
    readonly List<Ponto> historico = [];
    readonly SortedDictionary<uint, Resultado> resultados = [];
    readonly Dictionary<uint, double> picos = []; // maior clock visto em cada limite

    uint limite;
    double mhzP, usoTotal;
    int modoPedido = -1;            // modo da Acer que o usuário acabou de escolher
    readonly System.Diagnostics.Stopwatch desdeModo = new(), desdeBateria = new();
    const int EsperaFirmware = 4;   // segundos até valer o que o notebook responde
    int maxima, desdeTroca, hz, menorHz, maiorHz;
    bool preferirE;
    string tela, bateria = "";

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        medicoes.Nova += Receber;
        medicoes.TelaAberta = true;
        AtualizarBotoes();
    }

    // Chamado pela thread das leituras.
    void Receber(Leitura nova)
    {
        try { BeginInvoke((Action)(() => { if (!encerrar) Atualizar(nova); })); }
        catch (InvalidOperationException) { } // a janela foi fechada
    }

    void Atualizar(Leitura nova)
    {
        leitura = nova;
        LerEconomia();

        // Outro programa, ou a troca do plano de energia, pode ter mudado o limite.
        uint atual;
        try { atual = LimiteDeClock.Ler(); } catch (Exception) { atual = limite; }
        if (atual != limite) { limite = atual; desdeTroca = 0; }
        desdeTroca++;

        mhzP = leitura.Mhz(true);
        usoTotal = leitura.UsoTotal;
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

    void ControlarVentoinha(PerfilVentoinha perfil)
    {
        bool ligar = perfil != PerfilVentoinha.Acer;
        if (ligar && !Modelo.Testado && Preferencias.Ler("VentoinhaAceita", 0) == 0)
        {
            if (MessageBox.Show(this, $"O {Modelo.Nome} aceita os mesmos comandos de ventoinha, mas este programa ainda não foi testado nele.\n\nFique de olho na temperatura nos primeiros minutos. Para desfazer, clique em Automática (Acer).\n\nLigar mesmo assim?",
                "Utils Windows Acer", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            Preferencias.Gravar("VentoinhaAceita", 1);
        }
        if (ligar) sensor.Ligar();
        sensor.Perfil = perfil;
        Preferencias.Gravar("Ventoinha", (int)perfil);
        AtualizarBotoes();
        Invalidate();
    }

    void MudarModo(int modo)
    {
        modoPedido = modo;
        desdeModo.Restart();
        sensor.PedirModo(modo);
        AtualizarBotoes();
        Invalidate();
    }

    void LimitarBateria(bool ligar)
    {
        desdeBateria.Restart();
        sensor.PedirLimiteDaBateria(ligar);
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

    // Com o controle ligado, fechar só esconde a tela, para não perder os gráficos e a comparação.
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing && sensor.ControlarVentoinha) { e.Cancel = true; Hide(); }
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool descartar)
    {
        if (descartar)
        {
            encerrar = true;
            medicoes.Nova -= Receber;
            medicoes.TelaAberta = false;
            dica.Dispose();
            foreach (var f in new[] { pequena, normal, forte, grande }) f.Dispose();
            Icon = null; // o ícone é do programa principal
        }
        base.Dispose(descartar);
    }
}
