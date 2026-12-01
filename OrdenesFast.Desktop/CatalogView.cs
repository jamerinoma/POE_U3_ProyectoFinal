using OrdenesFast.Contracts;

namespace OrdenesFast.Desktop;

public sealed class CatalogView:UserControl
{
    private readonly MainForm _main;
    private readonly DataGridView _products=Theme.Grid(),_categories=Theme.Grid();
    private List<Categoria> _allCategories=[];
    public CatalogView(MainForm main)
    {
        _main=main;BackColor=Theme.Surface;
        var tabs=new TabControl{Dock=DockStyle.Fill,Font=Theme.Font(11)};Controls.Add(tabs);
        var productsTab=new TabPage("Productos y menú"){BackColor=Color.White,Padding=new Padding(10)};
        var categoriesTab=new TabPage("Categorías"){BackColor=Color.White,Padding=new Padding(10)};
        tabs.TabPages.Add(productsTab);tabs.TabPages.Add(categoriesTab);
        var barP=Theme.Row(57);var rp=Theme.Button("Actualizar",false,115);
        barP.Controls.Add(rp);
        if(main.User.Rol=="ADMIN")
        {
            var add=Theme.Button("Nuevo producto",true,150);var edit=Theme.Button("Editar producto",false,150);
            barP.Controls.Add(add);barP.Controls.Add(edit);
            add.Click+=async (_,_)=>await EditProduct(null);
            edit.Click+=async (_,_)=>{if(_products.CurrentRow?.DataBoundItem is Producto p)await EditProduct(p);else Theme.Info("Selecciona un producto.");};
        }
        productsTab.Controls.Add(_products);productsTab.Controls.Add(barP);
        var barC=Theme.Row(57);var rc=Theme.Button("Actualizar",false,115);barC.Controls.Add(rc);
        if(main.User.Rol=="ADMIN")
        {
            var add=Theme.Button("Nueva categoría",true,157);var edit=Theme.Button("Editar categoría",false,160);
            barC.Controls.Add(add);barC.Controls.Add(edit);
            add.Click+=async (_,_)=>await EditCategory(null);
            edit.Click+=async (_,_)=>{if(_categories.CurrentRow?.DataBoundItem is Categoria c)await EditCategory(c);else Theme.Info("Selecciona una categoría.");};
        }
        categoriesTab.Controls.Add(_categories);categoriesTab.Controls.Add(barC);
        rp.Click+=async (_,_)=>await RefreshDataAsync();rc.Click+=async (_,_)=>await RefreshDataAsync();
        Load+=async (_,_)=>await RefreshDataAsync();
    }
    private async Task RefreshDataAsync()=>await _main.Run(async()=>
    {
        _allCategories=await _main.Api.Get<List<Categoria>>("api/categories");
        _categories.DataSource=_allCategories;Theme.Columns(_categories);
        _products.DataSource=await _main.Api.Get<List<Producto>>("api/products");
        Theme.Columns(_products,"IdCategoria");
    });
    private async Task EditProduct(Producto? p)
    {
        using var dlg=new ProductDialog(_allCategories,p);
        if(dlg.ShowDialog(this)!=DialogResult.OK)return;
        await _main.Run(async()=>
        {
            if(p is null)await _main.Api.Post<ServerMessage>("api/products",dlg.Value);
            else await _main.Api.Put<ServerMessage>($"api/products/{p.IdProducto}",dlg.Value);
            await RefreshDataAsync();
        });
    }
    private async Task EditCategory(Categoria? c)
    {
        using var dlg=new CategoryDialog(c);
        if(dlg.ShowDialog(this)!=DialogResult.OK)return;
        await _main.Run(async()=>
        {
            if(c is null)await _main.Api.Post<ServerMessage>("api/categories",dlg.Value);
            else await _main.Api.Put<ServerMessage>($"api/categories/{c.IdCategoria}",dlg.Value);
            await RefreshDataAsync();
        });
    }
}
public sealed class CategoryDialog:Form
{
    private readonly TextBox _name=Theme.Input(300);
    private readonly CheckBox _active=new(){Text="Categoría activa",Checked=true,AutoSize=true};
    public CategoriaSave Value=>new(){Nombre=_name.Text.Trim(),Activa=_active.Checked};
    public CategoryDialog(Categoria? existing)
    {
        Text=existing is null?"Nueva categoría":"Editar categoría";Width=390;Height=245;
        StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.FixedDialog;
        MaximizeBox=false;BackColor=Theme.Surface;
        var col=Stack();Controls.Add(col);
        col.Controls.Add(Theme.Label("Nombre de la categoría",11,true));col.Controls.Add(_name);
        col.Controls.Add(_active);var save=Theme.Button("Guardar",true,300);col.Controls.Add(save);
        _name.Text=existing?.Nombre??"";_active.Checked=existing?.Activa??true;
        save.Click+=(_,_)=>{if(_name.Text.Trim().Length<2){Theme.Info("Indica una categoría válida.");return;}DialogResult=DialogResult.OK;};
    }
    internal static FlowLayoutPanel Stack()=>new(){Dock=DockStyle.Fill,Padding=new Padding(23,12,15,15),FlowDirection=FlowDirection.TopDown,WrapContents=false};
}
public sealed class ProductDialog:Form
{
    private readonly TextBox _name=Theme.Input(330);
    private readonly ComboBox _category=Theme.Combo(330);
    private readonly NumericUpDown _price=Theme.Number(150,0,9999999);
    private readonly CheckBox _active=new(){Text="Producto disponible",Checked=true,AutoSize=true};
    public ProductoSave Value=>new(){Nombre=_name.Text.Trim(),IdCategoria=((Categoria)_category.SelectedItem!).IdCategoria,
        PrecioReferencia=_price.Value,Activo=_active.Checked};
    public ProductDialog(List<Categoria> categories,Producto? existing)
    {
        Text=existing is null?"Nuevo producto":"Editar producto";Width=440;Height=392;
        StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.FixedDialog;
        MaximizeBox=false;BackColor=Theme.Surface;
        var col=CategoryDialog.Stack();Controls.Add(col);
        col.Controls.Add(Theme.Label("Categoría",10,true));
        _category.DataSource=categories.Where(x=>x.Activa||x.IdCategoria==existing?.IdCategoria).ToList();
        _category.DisplayMember="Nombre";_category.ValueMember="IdCategoria";
        if(existing is not null)_category.SelectedValue=existing.IdCategoria;
        col.Controls.Add(_category);
        col.Controls.Add(Theme.Label("Nombre del producto",10,true));col.Controls.Add(_name);
        col.Controls.Add(Theme.Label("Precio de referencia (no se realizan cobros)",10,true));
        _price.DecimalPlaces=2;_price.Increment=0.25m;col.Controls.Add(_price);
        col.Controls.Add(_active);
        var save=Theme.Button("Guardar producto",true,330);col.Controls.Add(save);
        _name.Text=existing?.Nombre??"";_price.Value=existing?.PrecioReferencia??0m;_active.Checked=existing?.Activo??true;
        save.Click+=(_,_)=>
        {
            if(_category.SelectedItem is not Categoria||_name.Text.Trim().Length<2){Theme.Info("Selecciona una categoría e indica un nombre válido.");return;}
            DialogResult=DialogResult.OK;
        };
    }
}
