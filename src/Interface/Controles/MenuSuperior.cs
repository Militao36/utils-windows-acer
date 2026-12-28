using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

// Barra no alto da janela: jogos adicionados pelo usuário e links do projeto.
class MenuSuperior : MenuStrip
{
    readonly ToolStripMenuItem jogos = new ToolStripMenuItem("Jogos") { ForeColor = Tema.Tinta };

    public MenuSuperior()
    {
        Renderer = new ToolStripProfessionalRenderer(new Cores()) { RoundedEdges = false };
        BackColor = Tema.Painel;
        Font = new Font("Segoe UI", 9.5f);
        Padding = new Padding(8, 4, 0, 4);
        jogos.DropDownOpening += delegate { MontarJogos(); };
        MontarJogos(); // sem itens, o menu não abriria
        Items.Add(jogos);
        Items.Add(Link("Ver projeto no GitHub", Projeto.Pagina));
        Items.Add(Link("Relatar um problema", Projeto.NovoProblema));
        Items.Add(Link("Contribuir", Projeto.Contribuir));
    }

    void MontarJogos()
    {
        jogos.DropDownItems.Clear();
        jogos.DropDownItems.Add(Item("Adicionar um jogo...", AdicionarJogo));
        jogos.DropDownItems.Add(Link("Sugerir um jogo para todos", Projeto.SugerirJogo));
        var meus = ListaDeJogos.DoUsuario();
        if (meus.Length == 0) return;
        jogos.DropDownItems.Add(new ToolStripSeparator());
        foreach (string exe in meus)
        {
            string caminho = exe;
            var item = Item("Remover " + Path.GetFileNameWithoutExtension(exe), () => ListaDeJogos.Remover(caminho));
            item.ToolTipText = exe;
            jogos.DropDownItems.Add(item);
        }
    }

    void AdicionarJogo()
    {
        using (var d = new OpenFileDialog { Title = "Escolha o .exe do jogo (não o do launcher)", Filter = "Programas (*.exe)|*.exe" })
            if (d.ShowDialog(FindForm()) == DialogResult.OK) ListaDeJogos.Adicionar(d.FileName);
    }

    static ToolStripMenuItem Item(string texto, Action acao)
    {
        return new ToolStripMenuItem(texto, null, delegate { acao(); }) { ForeColor = Tema.Tinta };
    }

    static ToolStripMenuItem Link(string texto, string endereco)
    {
        return Item(texto, () =>
        {
            try { Projeto.Abrir(endereco); }
            catch (Exception e) { MessageBox.Show("Não foi possível abrir o navegador (" + e.Message + ").\n\nEndereço: " + endereco, "Utils Windows Acer"); }
        });
    }

    class Cores : ProfessionalColorTable
    {
        public override Color MenuStripGradientBegin { get { return Tema.Painel; } }
        public override Color MenuStripGradientEnd { get { return Tema.Painel; } }
        public override Color MenuItemSelectedGradientBegin { get { return Tema.BotaoSobre; } }
        public override Color MenuItemSelectedGradientEnd { get { return Tema.BotaoSobre; } }
        public override Color MenuItemPressedGradientBegin { get { return Tema.Botao; } }
        public override Color MenuItemPressedGradientEnd { get { return Tema.Botao; } }
        public override Color ToolStripDropDownBackground { get { return Tema.Painel; } }
        public override Color ImageMarginGradientBegin { get { return Tema.Painel; } }
        public override Color ImageMarginGradientMiddle { get { return Tema.Painel; } }
        public override Color ImageMarginGradientEnd { get { return Tema.Painel; } }
        public override Color MenuItemSelected { get { return Tema.BotaoSobre; } }
        public override Color MenuBorder { get { return Tema.BotaoSobre; } }
        public override Color SeparatorDark { get { return Tema.BotaoSobre; } }
        public override Color SeparatorLight { get { return Tema.BotaoSobre; } }
        public override Color MenuItemBorder { get { return Tema.BotaoSobre; } }
    }
}
