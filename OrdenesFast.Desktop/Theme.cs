using System.Drawing.Drawing2D;

namespace OrdenesFast.Desktop;

internal static class Theme
{
    public static readonly Color Navy=Color.FromArgb(15,30,52);
    public static readonly Color NavyLight=Color.FromArgb(27,49,78);
    public static readonly Color Blue=Color.FromArgb(31,105,205);
    public static readonly Color PaleBlue=Color.FromArgb(231,241,255);
    public static readonly Color Surface=Color.FromArgb(245,248,252);
    public static readonly Color Ink=Color.FromArgb(30,45,66);
    public static readonly Color Muted=Color.FromArgb(104,119,137);
    public static readonly Color Border=Color.FromArgb(222,229,238);
    public static readonly Color Green=Color.FromArgb(27,132,100);
    public static readonly Color Orange=Color.FromArgb(196,119,35);
    public static readonly Color Red=Color.FromArgb(187,62,70);
    public static Font Font(float pt=10,FontStyle style=FontStyle.Regular)=>new("Segoe UI",pt,style);
    public static Form Window(string title,int width=940,int height=650)=>new()
    {
        Text=title,Width=width,Height=height,MinimumSize=new Size(Math.Min(width,760),Math.Min(height,550)),
        StartPosition=FormStartPosition.CenterParent,BackColor=Surface,Font=Font(),AutoScaleMode=AutoScaleMode.Font
    };
    public static Label Label(string text,float size=10,bool bold=false,Color? color=null)=>new()
    { Text=text,AutoSize=true,ForeColor=color??Ink,Font=Font(size,bold?FontStyle.Bold:FontStyle.Regular),Margin=new Padding(4,8,4,7) };
    public static Button Button(string title,bool primary=true,int width=130)
    {
        var b=new Button
        {
            Text=title,Width=width,Height=39,FlatStyle=FlatStyle.Flat,BackColor=primary?Blue:Color.White,
            ForeColor=primary?Color.White:Ink,Font=Font(10,FontStyle.Bold),Cursor=Cursors.Hand,
            Margin=new Padding(4,4,8,4),UseVisualStyleBackColor=false
        };
        b.FlatAppearance.BorderColor=primary?Blue:Border;
        b.FlatAppearance.BorderSize=1;
        return b;
    }
    public static TextBox Input(int width=210)=>new()
    { Width=width,Height=32,Font=Font(10),BorderStyle=BorderStyle.FixedSingle,Margin=new Padding(4,4,14,8) };
    public static ComboBox Combo(int width=210)=>new()
    { Width=width,Height=34,DropDownStyle=ComboBoxStyle.DropDownList,Font=Font(10),Margin=new Padding(4,4,12,8) };
    public static NumericUpDown Number(int width=105,int min=1,int max=99)=>new()
    {Width=width,Minimum=min,Maximum=max,Value=min,Font=Font(10),Margin=new Padding(4,4,12,8)};
    public static Panel Box(int pad=15)=>new(){BackColor=Color.White,Padding=new Padding(pad),Margin=new Padding(5)};
    public static FlowLayoutPanel Row(int height=52)=>new(){Dock=DockStyle.Top,Height=height,FlowDirection=FlowDirection.LeftToRight,WrapContents=false,AutoScroll=true,BackColor=Color.Transparent};
    public static DataGridView Grid()
    {
        var grid=new DataGridView
        {
            Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,
            AllowUserToResizeRows=false,AutoGenerateColumns=true,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,
            RowHeadersVisible=false,BackgroundColor=Color.White,BorderStyle=BorderStyle.None,
            SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false,
            EnableHeadersVisualStyles=false,ColumnHeadersHeight=42,
            GridColor=Border,Font=Font(10),ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle
            {BackColor=NavyLight,ForeColor=Color.White,Font=Font(10,FontStyle.Bold),SelectionBackColor=NavyLight},
            DefaultCellStyle=new DataGridViewCellStyle{BackColor=Color.White,ForeColor=Ink,SelectionBackColor=PaleBlue,SelectionForeColor=Ink}
        };
        grid.RowTemplate.Height=34;
        return grid;
    }
    public static void Columns(DataGridView grid,params string[] hidden)
    {
        foreach(DataGridViewColumn c in grid.Columns)
        {
            c.HeaderText=Human(c.HeaderText);
            if(hidden.Contains(c.Name,StringComparer.OrdinalIgnoreCase))c.Visible=false;
            if(c.ValueType==typeof(DateTime))c.DefaultCellStyle.Format="dd/MM/yyyy HH:mm";
            if(c.ValueType==typeof(decimal))c.DefaultCellStyle.Format="N2";
        }
    }
    private static string Human(string v)=>v.Replace("IdOrden","Orden #").Replace("NumeroMesa","Mesa").Replace("TipoServicio","Servicio")
        .Replace("ClienteNombre","Cliente").Replace("CreadoPor","Registró").Replace("Unidades","Unidades")
        .Replace("EnPreparacion","En preparación").Replace("IdCategoria","Categoría #").Replace("PrecioReferencia","Precio ref.")
        .Replace("IdProducto","Producto #").Replace("IdUsuario","Usuario #").Replace("DebeCambiarClave","Cambio de clave");
    public static void Fail(Exception e)=>MessageBox.Show(e.Message,"OrdenesFast",MessageBoxButtons.OK,MessageBoxIcon.Warning);
    public static bool Confirm(string msg)=>MessageBox.Show(msg,"Confirmar",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes;
    public static void Info(string msg)=>MessageBox.Show(msg,"OrdenesFast",MessageBoxButtons.OK,MessageBoxIcon.Information);
}
internal static class ThemeExtensions { public static T Also<T>(this T value,Action<T> action){action(value);return value;} }
internal sealed class GradientPanel:Panel
{
    internal Color StartColor = Theme.Navy;
    internal Color EndColor = Theme.NavyLight;
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if(ClientRectangle.Width==0 || ClientRectangle.Height==0)return;
        using var brush=new LinearGradientBrush(ClientRectangle,StartColor,EndColor,90f);
        e.Graphics.FillRectangle(brush,ClientRectangle);
    }
}
