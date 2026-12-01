using OrdenesFast.Contracts;

namespace OrdenesFast.Desktop;

public sealed class MainForm:Form
{
    public ApiClient Api { get; }
    public LoginOut User { get; }
    public bool LogoutRequested { get; private set; }
    private readonly Panel _content=new(){Dock=DockStyle.Fill,BackColor=Theme.Surface,Padding=new Padding(24)};
    private readonly Label _pageTitle=Theme.Label("Resumen operativo",17,true);
    private readonly FlowLayoutPanel _nav=new(){Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new Padding(8,22,8,5)};
    public MainForm(ApiClient api,LoginOut user)
    {
        Api=api;User=user;Text="OrdenesFast | Gestión de órdenes";WindowState=FormWindowState.Maximized;
        MinimumSize=new Size(1120,710);BackColor=Theme.Surface;Font=Theme.Font();
        var shell=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0),Padding=new Padding(0)};
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,215));
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        Controls.Add(shell);
        var left=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=2,ColumnCount=1,BackColor=Theme.Navy,Margin=new Padding(0)};
        left.RowStyles.Add(new RowStyle(SizeType.Absolute,76));
        left.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        shell.Controls.Add(left,0,0);
        var logo=new Label{Text="  ORDENESFAST",TextAlign=ContentAlignment.MiddleLeft,Dock=DockStyle.Fill,
            Font=Theme.Font(17,FontStyle.Bold),ForeColor=Color.White,BackColor=Theme.Navy};
        left.Controls.Add(logo,0,0);left.Controls.Add(_nav,0,1);
        var rightShell=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=2,ColumnCount=1,Margin=new Padding(0)};
        rightShell.RowStyles.Add(new RowStyle(SizeType.Absolute,72));
        rightShell.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        shell.Controls.Add(rightShell,1,0);
        var top=new Panel{Dock=DockStyle.Fill,BackColor=Color.White,Padding=new Padding(24,12,20,12)};
        rightShell.Controls.Add(top,0,0);rightShell.Controls.Add(_content,0,1);
        _pageTitle.Dock=DockStyle.Left;_pageTitle.AutoSize=false;_pageTitle.Width=500;_pageTitle.TextAlign=ContentAlignment.MiddleLeft;top.Controls.Add(_pageTitle);
        var profile=Theme.Button($"{user.Nombre}    {user.Rol}",false,230);profile.Dock=DockStyle.Right;top.Controls.Add(profile);
        var changeMenu=new ContextMenuStrip();changeMenu.Items.Add("Cambiar contraseña",null,async (_,_)=>await ChangePassword());
        changeMenu.Items.Add("Cerrar sesión",null,async(_,_)=>await Logout());profile.Click+=(_,_)=>changeMenu.Show(profile,new Point(0,profile.Height));
        Nav("Inicio",()=>_=OpenDashboard());
        if(user.Rol=="MESERO") Nav("Mis órdenes",()=>_=OpenOrders());
        if(user.Rol=="COCINA") Nav("Cocina",()=>_=OpenKitchen());
        if(user.Rol=="CAJERO") Nav("Caja",()=>_=OpenCaja());
        if(user.Rol=="ADMIN")
        {
            Nav("Órdenes    Consulta",()=>_=OpenOrders());
            Nav("Catálogo",()=>_=OpenCatalog());
            Nav("Usuarios",()=>_=OpenUsers());
            Nav("Reportes",()=>_=OpenReports());
        }
        Nav("Cerrar sesión",()=>_=Logout());
        Shown+=async (_,_)=>await OpenDashboard();
    }
    private void Nav(string label,Action click)
    {
        var btn=new Button{Text="   "+label,Width=185,Height=52,TextAlign=ContentAlignment.MiddleLeft,
            BackColor=Theme.Navy,ForeColor=Color.FromArgb(223,232,245),FlatStyle=FlatStyle.Flat,
            Cursor=Cursors.Hand,Font=Theme.Font(11),Margin=new Padding(4,3,4,2)};
        btn.FlatAppearance.BorderSize=0;
        btn.FlatAppearance.MouseOverBackColor=Theme.NavyLight;
        btn.Click+=(_,_)=>click();_nav.Controls.Add(btn);
    }
    private void Display(string title,Control view)
    {
        _pageTitle.Text=title;
        foreach(Control previous in _content.Controls.Cast<Control>().ToArray())previous.Dispose();
        _content.Controls.Clear();view.Dock=DockStyle.Fill;_content.Controls.Add(view);
    }
    public async Task Run(Func<Task> action)
    {
        try{Cursor=Cursors.WaitCursor;await action();}
        catch(Exception ex){Theme.Fail(ex);}
        finally{Cursor=Cursors.Default;}
    }
    private static Panel Page()
    {
        return new Panel{BackColor=Theme.Surface,Padding=new Padding(5)};
    }
    public async Task OpenDashboard()
    {
        var page=Page();Display("Resumen operativo",page);
        await Run(async ()=>
        {
            var d=await Api.Get<Dashboard>("api/dashboard");
            var cards=new TableLayoutPanel{Dock=DockStyle.Top,Height=208,ColumnCount=3,RowCount=2,Padding=new Padding(2)};
            for(int i=0;i<3;i++)cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,33.33f));
            cards.RowStyles.Add(new RowStyle(SizeType.Percent,50));cards.RowStyles.Add(new RowStyle(SizeType.Percent,50));
            var metrics=new (string,int,Color)[]{("REGISTRADAS",d.Registradas,Theme.Blue),("EN PREPARACIÓN",d.EnPreparacion,Theme.Orange),
                ("LISTAS",d.Listas,Theme.Green),("ENTREGADAS HOY",d.EntregadasHoy,Theme.Green),
                ("CANCELADAS HOY",d.CanceladasHoy,Theme.Red),("ÓRDENES DE HOY",d.TotalHoy,Theme.NavyLight)};
            for(int i=0;i<metrics.Length;i++)
            {
                var (name,value,color)=metrics[i];
                var c=new TableLayoutPanel{Dock=DockStyle.Fill,BackColor=Color.White,Padding=new Padding(16,7,8,8),RowCount=2,ColumnCount=1,Margin=new Padding(6)};
                c.RowStyles.Add(new RowStyle(SizeType.Absolute,25));
                c.RowStyles.Add(new RowStyle(SizeType.Percent,100));
                var l=Theme.Label(name,9,true,Theme.Muted);l.AutoSize=false;l.Dock=DockStyle.Fill;
                var v=Theme.Label(value.ToString(),23,true,color);v.AutoSize=false;v.Dock=DockStyle.Fill;
                v.Margin=new Padding(14,0,0,0);v.TextAlign=ContentAlignment.MiddleLeft;
                c.Controls.Add(l,0,0);c.Controls.Add(v,0,1);cards.Controls.Add(c,i%3,i/3);
            }
            var help=Theme.Label("Órdenes recientes    seguimiento en tiempo real",12,true);help.Dock=DockStyle.Top;help.Height=45;help.AutoSize=false;
            var grid=Theme.Grid();var orders=await Api.Get<List<Orden>>("api/orders");grid.DataSource=orders.Take(15).ToList();
            Theme.Columns(grid,"ClienteTelefono","ObservacionGeneral","Productos");
            grid.CellDoubleClick+=async (_,_)=>
            {
                if(grid.CurrentRow?.DataBoundItem is not Orden item)return;
                using var detail=new OrderDetailForm(this,item.IdOrden);
                detail.ShowDialog(this);
                await OpenDashboard();
            };
            var carousel=new FoodCarousel{Dock=DockStyle.Top,Height=225,Margin=new Padding(0,6,0,6)};
            page.Controls.Add(grid);page.Controls.Add(help);page.Controls.Add(carousel);page.Controls.Add(cards);
        });
    }
    public async Task OpenOrders()
    {
        var page=Page();Display("Control y seguimiento de órdenes",page);
        var grid=Theme.Grid();
        var bar=Theme.Row(58);var filter=Theme.Combo(180);
        filter.Items.AddRange(new object[]{"TODAS","REGISTRADA","EN_PREPARACION","LISTA","ENTREGADA","CANCELADA"});filter.SelectedIndex=0;
        var buscar=Theme.Input(180);buscar.PlaceholderText="N° de orden o cliente";
        var reload=Theme.Button("Consultar",false,120);var open=Theme.Button("Ver detalle",false,120);
        var nuevo=Theme.Button("Nueva orden",true,135);
        bar.Controls.Add(filter);bar.Controls.Add(buscar);bar.Controls.Add(reload);bar.Controls.Add(open);
        if(User.Rol=="MESERO")bar.Controls.Add(nuevo);
        page.Controls.Add(grid);page.Controls.Add(bar);
        async Task Refresh()=>await Run(async()=>
        {
            string q="api/orders?estado="+Uri.EscapeDataString(filter.SelectedItem?.ToString()=="TODAS"?"":filter.SelectedItem?.ToString()??"")+
                "&buscar="+Uri.EscapeDataString(buscar.Text.Trim());
            grid.DataSource=await Api.Get<List<Orden>>(q);
            Theme.Columns(grid,"ClienteTelefono","ObservacionGeneral","Productos");
        });
        reload.Click+=async (_,_)=>await Refresh();filter.SelectedIndexChanged+=async (_,_)=>await Refresh();
        buscar.KeyDown+=async (_,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;await Refresh();}};
        async Task Detail()
        {
            if(grid.CurrentRow?.DataBoundItem is not Orden order){Theme.Info("Selecciona una orden.");return;}
            using var dlg=new OrderDetailForm(this,order.IdOrden);
            dlg.ShowDialog(this);await Refresh();
        }
        open.Click+=async (_,_)=>await Detail();grid.CellDoubleClick+=async (_,_)=>await Detail();
        nuevo.Click+=async (_,_)=>
        {
            using var dlg=new NewOrderForm(this);
            if(dlg.ShowDialog(this)==DialogResult.OK)await Refresh();
        };
        await Refresh();
    }
    private async Task OpenKitchen()
    {
        var page=Page();Display("Cocina    Preparación",page);
        page.Controls.Add(new KitchenView(this){Dock=DockStyle.Fill});
        await Task.CompletedTask;
    }
    private async Task OpenCaja()
    {
        var page=Page();Display("Caja",page);
        page.Controls.Add(new CajaView(this){Dock=DockStyle.Fill});
        await Task.CompletedTask;
    }
    private async Task OpenCatalog()
    {
        var page=Page();Display("Catálogo de productos",page);
        page.Controls.Add(new CatalogView(this){Dock=DockStyle.Fill});
        await Task.CompletedTask;
    }
    private async Task OpenUsers()
    {
        var page=Page();Display("Usuarios y permisos",page);
        page.Controls.Add(new UsersView(this){Dock=DockStyle.Fill});
        await Task.CompletedTask;
    }
    private async Task OpenReports()
    {
        var page=Page();Display("Reportes operativos",page);
        page.Controls.Add(new ReportsView(this){Dock=DockStyle.Fill});
        await Task.CompletedTask;
    }
    private async Task ChangePassword()
    {
        using var dlg=new ChangePasswordForm();
        if(dlg.ShowDialog(this)!=DialogResult.OK)return;
        await Run(async()=>
        {
            await Api.Post<ServerMessage>("api/auth/password",new ChangePasswordIn{Actual=dlg.Actual,Nueva=dlg.Nueva});
            Theme.Info("Contraseña actualizada. Inicia sesión nuevamente.");await Logout();
        });
    }
    private async Task Logout()
    {
        try{await Api.Logout();}
        catch(Exception){}
        LogoutRequested=true;
        Close();
    }

}
