using System.ComponentModel;
using OrdenesFast.Contracts;

namespace OrdenesFast.Desktop;

public sealed class NewOrderForm:Form
{
    private readonly MainForm _parent;
    private readonly ComboBox _tipo=Theme.Combo(145),_categorias=Theme.Combo(200);
    private readonly NumericUpDown _mesa=Theme.Number(80,1,999),_cantidad=Theme.Number(72,1,99);
    private readonly TextBox _cliente=Theme.Input(150),_telefono=Theme.Input(140),_notaGeneral=Theme.Input(400),_obsLinea=Theme.Input(250);
    private readonly DataGridView _menu=Theme.Grid(),_carrito=Theme.Grid();
    private readonly BindingList<CartRow> _lineas=[];
    private List<Producto> _products=[];
    private List<Categoria> _categories=[];
    private readonly Button _guardar=Theme.Button("Guardar orden",true,160);
    public NewOrderForm(MainForm parent)
    {
        _parent=parent;Text="OrdenesFast | Nueva orden";Width=1180;Height=750;
        MinimumSize=new Size(1040,680);StartPosition=FormStartPosition.CenterParent;
        BackColor=Theme.Surface;Font=Theme.Font();
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Margin=new Padding(0)};
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,163));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,64));
        Controls.Add(layout);
        var top=new TableLayoutPanel{Height=163,Dock=DockStyle.Fill,Padding=new Padding(18,8,18,4),BackColor=Color.White,
            ColumnCount=1,RowCount=3};
        top.RowStyles.Add(new RowStyle(SizeType.Absolute,45));
        top.RowStyles.Add(new RowStyle(SizeType.Absolute,55));
        top.RowStyles.Add(new RowStyle(SizeType.Absolute,55));
        layout.Controls.Add(top,0,0);
        var heading=Theme.Label("Crear orden de comida",19,true);heading.Dock=DockStyle.Fill;top.Controls.Add(heading,0,0);
        var r1=Theme.Row();top.Controls.Add(r1,0,1);
        r1.Controls.Add(Theme.Label("Servicio",10,true));_tipo.Items.AddRange(new object[]{"MESA","PARA_LLEVAR"});_tipo.SelectedIndex=0;r1.Controls.Add(_tipo);
        r1.Controls.Add(Theme.Label("Mesa #",10,true));r1.Controls.Add(_mesa);
        r1.Controls.Add(Theme.Label("Cliente (opcional)",10,true));_cliente.PlaceholderText="Nombre de referencia";r1.Controls.Add(_cliente);
        r1.Controls.Add(Theme.Label("Teléfono",10,true));r1.Controls.Add(_telefono);
        var r2=Theme.Row(50);top.Controls.Add(r2,0,2);
        r2.Controls.Add(Theme.Label("Observación general",10,true));_notaGeneral.PlaceholderText="Instrucciones para toda la orden";r2.Controls.Add(_notaGeneral);
        _tipo.SelectedIndexChanged+=(_,_)=>_mesa.Enabled=_tipo.SelectedItem?.ToString()=="MESA";

        var central=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Padding=new Padding(12)};
        central.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,53));central.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,47));
        layout.Controls.Add(central,0,1);
        var left=Theme.Box();var right=Theme.Box();left.Dock=DockStyle.Fill;right.Dock=DockStyle.Fill;
        central.Controls.Add(left,0,0);central.Controls.Add(right,1,0);
        var leftTitle=Theme.Label("Selecciona productos del catálogo",12,true);leftTitle.Dock=DockStyle.Top;
        var filter=Theme.Row(54);filter.Controls.Add(Theme.Label("Categoría",10,true));filter.Controls.Add(_categorias);
        left.Controls.Add(_menu);left.Controls.Add(filter);left.Controls.Add(leftTitle);
        var rightTitle=Theme.Label("Productos de la orden",12,true);rightTitle.Dock=DockStyle.Top;
        var toolbar=Theme.Row(92);toolbar.WrapContents=true;
        var add=Theme.Button("Agregar producto",true,153);var remove=Theme.Button("Quitar línea",false,120);
        toolbar.Controls.Add(Theme.Label("Cantidad",10,true));toolbar.Controls.Add(_cantidad);
        toolbar.Controls.Add(Theme.Label("Nota del producto",10,true));_obsLinea.PlaceholderText="Ej. sin cebolla";toolbar.Controls.Add(_obsLinea);
        toolbar.Controls.Add(add);toolbar.Controls.Add(remove);
        right.Controls.Add(_carrito);right.Controls.Add(toolbar);right.Controls.Add(rightTitle);
        _carrito.DataSource=_lineas;Theme.Columns(_carrito,"IdProducto");
        var foot=Theme.Row(64);foot.Padding=new Padding(18,8,10,8);foot.BackColor=Color.White;
        var back=Theme.Button("Cancelar",false,125);foot.Controls.Add(back);foot.Controls.Add(_guardar);
        layout.Controls.Add(foot,0,2);foot.Dock=DockStyle.Fill;back.Click+=(_,_)=>Close();
        _categorias.SelectedIndexChanged+=(_,_)=>FilterMenu();
        add.Click+=(_,_)=>Add();_menu.CellDoubleClick+=(_,_)=>Add();
        remove.Click+=(_,_)=>{if(_carrito.CurrentRow?.DataBoundItem is CartRow row)_lineas.Remove(row);};
        _guardar.Click+=async (_,_)=>await Save();
        Shown+=async (_,_)=>await LoadData();
    }
    private async Task LoadData()
    {
        await _parent.Run(async()=>
        {
            _categories=await _parent.Api.Get<List<Categoria>>("api/categories");
            _products=await _parent.Api.Get<List<Producto>>("api/products");
            _categorias.DataSource=_categories.Where(c=>c.Activa).ToList();
            _categorias.DisplayMember="Nombre";_categorias.ValueMember="IdCategoria";FilterMenu();
        });
    }
    private void FilterMenu()
    {
        if(_categorias.SelectedItem is not Categoria category)return;
        _menu.DataSource=_products.Where(p=>p.Activo&&p.IdCategoria==category.IdCategoria).ToList();
        Theme.Columns(_menu,"IdProducto","IdCategoria","Categoria","Activo");
    }
    private void Add()
    {
        if(_menu.CurrentRow?.DataBoundItem is not Producto prod){Theme.Info("Selecciona un producto.");return;}
        if(_obsLinea.Text.Length>250){Theme.Info("La nota de producto admite un máximo de 250 caracteres.");return;}
        _lineas.Add(new CartRow{IdProducto=prod.IdProducto,Producto=prod.Nombre,Cantidad=(int)_cantidad.Value,Observacion=_obsLinea.Text.Trim()});
        _obsLinea.Clear();_cantidad.Value=1;
    }
    private async Task Save()
    {
        if(_lineas.Count==0){Theme.Info("Agrega al menos un producto.");return;}
        if(_lineas.Count>50){Theme.Info("Máximo 50 líneas por orden.");return;}
        if(_cliente.Text.Length>100||_telefono.Text.Length>25||_notaGeneral.Text.Length>300){Theme.Info("Uno de los campos excede la longitud permitida.");return;}
        if(!Theme.Confirm("¿Registrar la orden con "+_lineas.Count+" líneas?"))return;
        _guardar.Enabled=false;
        try
        {
            var tipo=_tipo.SelectedItem?.ToString()??"MESA";
            var req=new OrdenNueva{TipoServicio=tipo,NumeroMesa=tipo=="MESA"?(int)_mesa.Value:null,
                ClienteNombre=_cliente.Text,ClienteTelefono=_telefono.Text,ObservacionGeneral=_notaGeneral.Text,
                Lineas=_lineas.Select(x=>new LineaNueva{IdProducto=x.IdProducto,Cantidad=x.Cantidad,Observacion=x.Observacion}).ToList()};
            var result=await _parent.Api.Post<CreatedId>("api/orders",req);
            Theme.Info($"Orden #{result.IdOrden} registrada correctamente.");DialogResult=DialogResult.OK;Close();
        }
        catch(Exception e){Theme.Fail(e);}finally{_guardar.Enabled=true;}
    }
    private sealed class CartRow
    {
        public int IdProducto { get; set; }
        public string Producto { get; set; }="";
        public int Cantidad { get; set; }
        public string Observacion { get; set; }="";
    }
}
