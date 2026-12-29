// PRINT CLAUDE: atalho -> seleciona a área -> salva o PNG na pasta -> copia o CAMINHO.
// Compilar com compilar.ps1 (csc do .NET Framework 4, C# 5). Configuração em config.ini.
// Usa só RegisterHotKey: não monitora o teclado e não toca em outros programas.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Print Claude")]
[assembly: AssemblyVersion("1.1.0.0")]

static class Win
{
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
    [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] public static extern short GetKeyState(int vk);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr depois, int x, int y, int w, int hh, uint flags);
}

class Config
{
    public string Pasta;
    public string Atalho = "Alt+PageUp";
    public uint Mod;
    public uint Tecla;

    static string Arquivo { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config.ini"); } }

    public static string Nome(uint mod, uint tecla)
    {
        string n;
        Keys k = (Keys)tecla;
        if (k == Keys.PageUp) n = "PageUp";
        else if (k == Keys.PageDown) n = "PageDown";
        else if (k == Keys.PrintScreen) n = "PrintScreen";
        else if (k == Keys.Enter) n = "Enter";
        else if (k >= Keys.D0 && k <= Keys.D9) n = ((char)tecla).ToString();
        else n = k.ToString();
        return ((mod & 8) != 0 ? "Win+" : "") + ((mod & 2) != 0 ? "Ctrl+" : "") +
               ((mod & 1) != 0 ? "Alt+" : "") + ((mod & 4) != 0 ? "Shift+" : "") + n;
    }

    // devolve null se a combinação serve, ou o motivo da recusa
    public static string Recusa(uint mod, uint tecla)
    {
        Keys k = (Keys)tecla;
        bool sozinha = (k >= Keys.F1 && k <= Keys.F24) || k == Keys.PageUp || k == Keys.PageDown || k == Keys.PrintScreen
            || k == Keys.Insert || k == Keys.Home || k == Keys.End || k == Keys.Pause || k == Keys.Scroll;
        if ((mod & 11) == 0 && !sozinha) return "Junte Ctrl, Alt ou Win a essa tecla.";
        if (mod == 2 && "ACSVXZ".IndexOf((char)tecla) >= 0) return "Essa combinação já serve para copiar, colar, salvar...";
        if (mod == 1 && (k == Keys.F4 || k == Keys.Tab)) return "O Windows já usa essa combinação.";
        return null;
    }

    public void GravarAtalho()
    {
        List<string> linhas = new List<string>();
        if (File.Exists(Arquivo)) linhas.AddRange(File.ReadAllLines(Arquivo));
        linhas.RemoveAll(delegate(string l) { return l.Split('=')[0].Trim().ToLowerInvariant() == "atalho"; });
        linhas.Add("atalho=" + Atalho);
        File.WriteAllLines(Arquivo, linhas.ToArray());
    }

    public static Config Ler()
    {
        Config c = new Config();
        c.Pasta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @"Downloads\PRINTS");
        string ini = Arquivo;
        if (File.Exists(ini))
        {
            foreach (string bruta in File.ReadAllLines(ini))
            {
                string l = bruta.Trim();
                int i = l.IndexOf('=');
                if (i < 1 || l.StartsWith("#")) continue;
                string k = l.Substring(0, i).Trim().ToLowerInvariant();
                string v = l.Substring(i + 1).Trim();
                if (v.Length == 0) continue;
                if (k == "pasta") c.Pasta = Environment.ExpandEnvironmentVariables(v);
                if (k == "atalho") c.Atalho = v;
            }
        }
        foreach (string parte in c.Atalho.Split('+'))
        {
            string p = parte.Trim();
            switch (p.ToLowerInvariant())
            {
                case "alt": c.Mod |= 1; break;
                case "ctrl": c.Mod |= 2; break;
                case "shift": c.Mod |= 4; break;
                case "win": c.Mod |= 8; break;
                default:
                    if (p.Length == 1 && char.IsDigit(p[0])) p = "D" + p;
                    Keys t;
                    if (Enum.TryParse<Keys>(p, true, out t)) c.Tecla = (uint)t;
                    break;
            }
        }
        return c;
    }
}

static class Captura
{
    public static Bitmap Congelar(Rectangle r)
    {
        Bitmap b = new Bitmap(r.Width, r.Height, PixelFormat.Format24bppRgb);
        using (Graphics g = Graphics.FromImage(b))
            g.CopyFromScreen(r.Left, r.Top, 0, 0, r.Size, CopyPixelOperation.SourceCopy);
        return b;
    }

    // r em coordenadas do bitmap (origem 0,0)
    public static string Salvar(Bitmap tela, Rectangle r, string pasta)
    {
        Directory.CreateDirectory(pasta);
        string baseNome = Path.Combine(pasta, "print_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss"));
        string arq = baseNome + ".png";
        for (int n = 2; File.Exists(arq); n++) arq = baseNome + "_" + n + ".png";
        using (Bitmap corte = tela.Clone(r, tela.PixelFormat))
            corte.Save(arq, ImageFormat.Png);
        return arq;
    }

    public static void CopiarCaminho(string arq)
    {
        // insiste por 1 s se outro programa estiver segurando a área de transferência
        Clipboard.SetDataObject(arq, true, 10, 100);
    }
}

class Seletor : Form
{
    readonly Bitmap tela;
    readonly Bitmap escura;
    readonly Rectangle area;
    Point inicio;
    bool arrastando;
    public Rectangle Escolha;

    public Seletor(Bitmap tela, Rectangle area)
    {
        this.tela = tela;
        this.area = area;
        escura = new Bitmap(tela.Width, tela.Height, PixelFormat.Format32bppPArgb);
        using (Graphics g = Graphics.FromImage(escura))
        using (Brush b = new SolidBrush(Color.FromArgb(110, 0, 0, 0)))
        {
            Rectangle tudo = new Rectangle(0, 0, tela.Width, tela.Height);
            g.DrawImage(tela, tudo, tudo, GraphicsUnit.Pixel);
            g.FillRectangle(b, tudo);
        }
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        KeyPreview = true;
        Cursor = Cursors.Cross;
        Bounds = area;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        // o Windows limita o tamanho de janelas; aqui força a área de todos os monitores
        Win.SetWindowPos(Handle, new IntPtr(-1), area.X, area.Y, area.Width, area.Height, 0x0400);
        Win.SetForegroundWindow(Handle);
        Activate();
    }

    static Rectangle Entre(Point a, Point b)
    {
        return Rectangle.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
    }

    void Cancelar() { DialogResult = DialogResult.Cancel; }

    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Cancelar(); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right) { Cancelar(); return; }
        if (e.Button != MouseButtons.Left) return;
        inicio = e.Location;
        Escolha = Rectangle.Empty;
        arrastando = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!arrastando) return;
        Rectangle antes = Escolha;
        Escolha = Entre(inicio, e.Location);
        antes.Inflate(3, 3);
        Rectangle agora = Escolha;
        agora.Inflate(3, 3);
        Invalidate(antes);
        Invalidate(agora);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (!arrastando || e.Button != MouseButtons.Left) return;
        arrastando = false;
        Escolha = Rectangle.Intersect(Entre(inicio, e.Location), new Rectangle(0, 0, tela.Width, tela.Height));
        // clique sem arrastar não vira print: deixa tentar de novo
        if (Escolha.Width < 5 || Escolha.Height < 5) { Escolha = Rectangle.Empty; Invalidate(); return; }
        DialogResult = DialogResult.OK;
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(escura, e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel);
        if (Escolha.Width > 0 && Escolha.Height > 0)
        {
            g.DrawImage(tela, Escolha, Escolha, GraphicsUnit.Pixel);
            g.PixelOffsetMode = PixelOffsetMode.Default;
            using (Pen p = new Pen(Color.FromArgb(0, 240, 80), 1))
                g.DrawRectangle(p, Escolha.X - 1, Escolha.Y - 1, Escolha.Width + 1, Escolha.Height + 1);
        }
    }

    protected override void Dispose(bool d)
    {
        if (d) escura.Dispose();
        base.Dispose(d);
    }
}

class Aviso : Form
{
    readonly System.Windows.Forms.Timer relogio = new System.Windows.Forms.Timer();

    public Aviso(string texto, bool erro)
    {
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        BackColor = Color.FromArgb(28, 28, 30);
        Label l = new Label();
        l.Text = texto;
        l.AutoSize = true;
        l.MaximumSize = new Size(520, 0);
        l.Font = new Font("Segoe UI", 11f);
        l.ForeColor = erro ? Color.FromArgb(255, 120, 110) : Color.White;
        l.Location = new Point(18, 13);
        Controls.Add(l);
        ClientSize = new Size(l.PreferredWidth + 36, l.PreferredHeight + 26);
        Rectangle t = Screen.FromPoint(Cursor.Position).WorkingArea;
        Location = new Point(t.Right - Width - 20, t.Bottom - Height - 20);
        relogio.Interval = erro ? 6000 : 1800;
        relogio.Tick += delegate { Close(); };
        relogio.Start();
    }

    // aparece sem tirar o foco do programa em uso, e o clique atravessa
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams c = base.CreateParams;
            c.ExStyle |= 0x08000000 | 0x80 | 0x8 | 0x20;
            return c;
        }
    }

    protected override void Dispose(bool d)
    {
        if (d) relogio.Dispose();
        base.Dispose(d);
    }
}

// Janela "Trocar atalho": mostra a combinação apertada e só fecha se ela for aceita.
class TrocaAtalho : Form
{
    readonly Label combinacao = new Label();
    readonly Label recado = new Label();
    readonly Button salvar = new Button();
    readonly Func<uint, uint, string> aplicar;
    uint mod, tecla;

    public TrocaAtalho(uint mod, uint tecla, Func<uint, uint, string> aplicar)
    {
        this.mod = mod;
        this.tecla = tecla;
        this.aplicar = aplicar;
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "Print Claude";
        Font = new Font("Segoe UI", 10f);
        BackColor = Color.White;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowIcon = false;
        TopMost = true;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(380, 206);

        Label titulo = new Label();
        titulo.Text = "Aperte a nova combinação de teclas";
        titulo.SetBounds(20, 18, 340, 24);
        combinacao.SetBounds(20, 48, 340, 54);
        combinacao.TextAlign = ContentAlignment.MiddleCenter;
        combinacao.Font = new Font("Segoe UI Semibold", 16f);
        combinacao.BackColor = Color.FromArgb(242, 242, 247);
        combinacao.Text = tecla == 0 ? "" : Config.Nome(mod, tecla);
        recado.SetBounds(20, 108, 340, 40);
        recado.ForeColor = Color.FromArgb(190, 40, 30);
        salvar.Text = "Salvar";
        salvar.SetBounds(164, 158, 94, 32);
        salvar.Enabled = tecla != 0;
        salvar.Click += delegate { Salvar(); };
        Button cancelar = new Button();
        cancelar.Text = "Cancelar";
        cancelar.SetBounds(266, 158, 94, 32);
        cancelar.DialogResult = DialogResult.Cancel;
        Controls.AddRange(new Control[] { titulo, combinacao, recado, salvar, cancelar });
        AcceptButton = salvar;
        CancelButton = cancelar;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Win.SetForegroundWindow(Handle);
        Activate();
        salvar.Focus();
    }

    void Salvar()
    {
        string erro = aplicar(mod, tecla);
        if (erro == null) DialogResult = DialogResult.OK;
        else recado.Text = erro;
    }

    void Receber(Keys k)
    {
        uint m = 0;
        if ((ModifierKeys & Keys.Alt) != 0) m |= 1;
        if ((ModifierKeys & Keys.Control) != 0) m |= 2;
        if ((ModifierKeys & Keys.Shift) != 0) m |= 4;
        if (Win.GetKeyState(0x5B) < 0 || Win.GetKeyState(0x5C) < 0) m |= 8;
        mod = m;
        tecla = (uint)k;
        combinacao.Text = Config.Nome(mod, tecla);
        string motivo = Config.Recusa(mod, tecla);
        recado.Text = motivo ?? "";
        salvar.Enabled = motivo == null;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys dados)
    {
        Keys k = dados & Keys.KeyCode;
        bool semMod = (dados & Keys.Modifiers) == 0;
        if (semMod && (k == Keys.Escape || k == Keys.Enter || k == Keys.Tab || k == Keys.Space))
            return base.ProcessCmdKey(ref msg, dados);
        if (k == Keys.ControlKey || k == Keys.ShiftKey || k == Keys.Menu || k == Keys.LWin || k == Keys.RWin) return true;
        Receber(k);
        return true;
    }

    // o PrintScreen só chega ao soltar a tecla
    protected override bool ProcessKeyPreview(ref Message m)
    {
        if ((m.Msg == 0x101 || m.Msg == 0x105) && (Keys)(int)m.WParam == Keys.PrintScreen) { Receber(Keys.PrintScreen); return true; }
        return base.ProcessKeyPreview(ref m);
    }
}

class Principal : Form
{
    readonly ToolStripItem itemTirar;
    readonly Config cfg;
    readonly NotifyIcon icone;
    Aviso aviso;
    bool ocupado;

    public Principal(Config c)
    {
        cfg = c;
        ShowInTaskbar = false;
        ContextMenuStrip menu = new ContextMenuStrip();
        itemTirar = menu.Items.Add("", null, delegate { Tirar(); });
        menu.Items.Add("Trocar atalho...", null, delegate { TrocarAtalho(); });
        menu.Items.Add("Abrir pasta dos prints", null, delegate
        {
            Directory.CreateDirectory(cfg.Pasta);
            Process.Start("explorer.exe", "\"" + cfg.Pasta + "\"");
        });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Sair", null, delegate { Application.Exit(); });
        icone = new NotifyIcon();
        icone.Icon = Desenhar();
        Rotular(true);
        icone.ContextMenuStrip = menu;
        icone.Visible = true;
        CreateHandle();
        if (!Registrar(cfg.Mod, cfg.Tecla))
        {
            Rotular(false);
            Avisar("O atalho " + cfg.Atalho + " não está disponível. Botão direito no ícone > Trocar atalho.", true);
        }
    }

    bool Registrar(uint mod, uint tecla)
    {
        return tecla != 0 && Win.RegisterHotKey(Handle, 1, mod | 0x4000, tecla);
    }

    void Rotular(bool ativo)
    {
        itemTirar.Text = "Tirar print" + (ativo ? " (" + cfg.Atalho + ")" : "");
        icone.Text = ativo ? "Print Claude (" + cfg.Atalho + ")" : "Print Claude: atalho indisponível";
    }

    void TrocarAtalho()
    {
        if (ocupado) return;
        ocupado = true;
        FecharAviso();
        // solta o atalho atual para a janela conseguir receber as teclas
        Win.UnregisterHotKey(Handle, 1);
        bool trocou = false;
        try
        {
            using (TrocaAtalho t = new TrocaAtalho(cfg.Mod, cfg.Tecla, delegate(uint m, uint k)
            {
                if (!Registrar(m, k)) return "Outro programa ou o Windows já usa " + Config.Nome(m, k) + ". Tente outra.";
                cfg.Mod = m;
                cfg.Tecla = k;
                cfg.Atalho = Config.Nome(m, k);
                trocou = true;
                return null;
            })) t.ShowDialog();
            if (IsDisposed) return;
            if (!trocou) { Rotular(Registrar(cfg.Mod, cfg.Tecla)); return; }
            Rotular(true);
            cfg.GravarAtalho();
            Avisar("Atalho novo: " + cfg.Atalho, false);
        }
        catch (Exception ex) { Avisar("O atalho vale só até fechar o programa, não foi gravado: " + ex.Message, true); }
        finally { ocupado = false; }
    }

    protected override void SetVisibleCore(bool v) { base.SetVisibleCore(false); }

    static Icon Desenhar()
    {
        using (Bitmap b = new Bitmap(32, 32))
        using (Graphics g = Graphics.FromImage(b))
        using (Pen p = new Pen(Color.FromArgb(0, 240, 80), 4))
        {
            g.DrawLines(p, new Point[] { new Point(4, 13), new Point(4, 4), new Point(13, 4) });
            g.DrawLines(p, new Point[] { new Point(19, 4), new Point(28, 4), new Point(28, 13) });
            g.DrawLines(p, new Point[] { new Point(28, 19), new Point(28, 28), new Point(19, 28) });
            g.DrawLines(p, new Point[] { new Point(13, 28), new Point(4, 28), new Point(4, 19) });
            return Icon.FromHandle(b.GetHicon());
        }
    }

    void Avisar(string texto, bool erro)
    {
        FecharAviso();
        aviso = new Aviso(texto, erro);
        aviso.Show();
    }

    void FecharAviso()
    {
        if (aviso != null && !aviso.IsDisposed) { aviso.Close(); Application.DoEvents(); }
        aviso = null;
    }

    void Tirar()
    {
        if (ocupado) return;
        ocupado = true;
        string arq = null;
        try
        {
            FecharAviso();
            Rectangle area = SystemInformation.VirtualScreen;
            using (Bitmap tela = Captura.Congelar(area))
            using (Seletor s = new Seletor(tela, area))
            {
                if (s.ShowDialog() != DialogResult.OK) return;
                s.Hide();
                arq = Captura.Salvar(tela, s.Escolha, cfg.Pasta);
            }
            Captura.CopiarCaminho(arq);
            Avisar("Print salvo, caminho copiado", false);
        }
        catch (Exception ex)
        {
            Avisar(arq == null ? "O print não foi salvo: " + ex.Message
                               : "Print salvo, mas o caminho não foi copiado: " + arq, true);
        }
        finally { ocupado = false; }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0312) { Tirar(); return; }
        base.WndProc(ref m);
    }

    protected override void Dispose(bool d)
    {
        if (d)
        {
            if (IsHandleCreated) Win.UnregisterHotKey(Handle, 1);
            icone.Visible = false;
            icone.Dispose();
        }
        base.Dispose(d);
    }
}

static class Programa
{
    [STAThread]
    static int Main(string[] a)
    {
        Win.SetProcessDpiAwarenessContext(new IntPtr(-4));
        Config cfg = Config.Ler();

        // --teste x y largura altura [pasta]: salva e copia sem abrir o seletor (coordenadas da tela)
        if (a.Length >= 5 && a[0] == "--teste")
        {
            Rectangle v = SystemInformation.VirtualScreen;
            Rectangle r = new Rectangle(int.Parse(a[1]) - v.X, int.Parse(a[2]) - v.Y, int.Parse(a[3]), int.Parse(a[4]));
            using (Bitmap tela = Captura.Congelar(v))
                Captura.CopiarCaminho(Captura.Salvar(tela, r, a.Length > 5 ? a[5] : cfg.Pasta));
            return 0;
        }

        bool novo;
        using (Mutex unico = new Mutex(true, "PrintClaude_instancia_unica", out novo))
        {
            if (!novo) return 0;
            Application.EnableVisualStyles();
            using (Principal p = new Principal(cfg)) Application.Run(p);
        }
        return 0;
    }
}
