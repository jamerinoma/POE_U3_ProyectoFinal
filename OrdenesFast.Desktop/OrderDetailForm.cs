using OrdenesFast.Contracts;

namespace OrdenesFast.Desktop;

public sealed class OrderDetailForm : Form
{
    private readonly MainForm _parent;
    private readonly int _id;
    private readonly Label _head=Theme.Label("",15,true);
    private readonly Label _sub=Theme.Label("",10,false,Theme.Muted);
    private readonly DataGridView _grid=Theme.Grid(),_history=Theme.Grid();
    private readonly ComboBox _state=Theme.Combo(200);
    private readonly TextBox _reason=Theme.Input(250);
    private readonly Button _change=Theme.Button("Actualizar estado",true,170);
    private readonly Button _pdf=Theme.Button("Guardar PDF",false,170);
    private OrdenDetalle? _detail;
    public OrderDetailForm(MainForm parent,int id)
    {
        _parent=parent;_id=id;Text=$"OrdenesFast | Orden #{id}";Width=1010;Height=750;
        MinimumSize=new Size(950,680);StartPosition=FormStartPosition.CenterParent;
        BackColor=Theme.Surface;Font=Theme.Font();
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=3,ColumnCount=1,Margin=new Padding(0)};
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,125));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,124));
        Controls.Add(layout);
        var top=new Panel{Dock=DockStyle.Fill,Padding=new Padding(20,16,20,12),BackColor=Color.White};
        layout.Controls.Add(top,0,0);
        _head.AutoSize=false;_head.Dock=DockStyle.Top;_head.Height=48;
        _sub.AutoSize=false;_sub.Dock=DockStyle.Fill;
        top.Controls.Add(_sub);top.Controls.Add(_head);
        var tabs=new TabControl{Dock=DockStyle.Fill,Font=Theme.Font(10)};
        var details=new TabPage("Productos y precios"){Padding=new Padding(12)};
        var history=new TabPage("Historial de estados"){Padding=new Padding(12)};
        details.Controls.Add(_grid);history.Controls.Add(_history);
        tabs.TabPages.Add(details);tabs.TabPages.Add(history);
        layout.Controls.Add(tabs,0,1);
        var footer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Padding=new Padding(18,6,12,10),BackColor=Color.White};
        footer.RowStyles.Add(new RowStyle(SizeType.Absolute,51));
        footer.RowStyles.Add(new RowStyle(SizeType.Absolute,50));
        var first=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,AutoScroll=false};
        first.Controls.Add(Theme.Label("Nuevo estado",10,true));first.Controls.Add(_state);
        _reason.PlaceholderText="Motivo al cancelar";first.Controls.Add(_reason);
        var second=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,AutoScroll=false};
        second.Controls.Add(_change);second.Controls.Add(_pdf);
        footer.Controls.Add(first,0,0);footer.Controls.Add(second,0,1);
        layout.Controls.Add(footer,0,2);
        if(parent.User.Rol=="CAJERO")
        {
            first.Visible=false;_change.Visible=false;
            _pdf.Text="Guardar ticket PDF";
        }
        else if(parent.User.Rol=="ADMIN")
        {
            first.Visible=false;_change.Visible=false;
        }
        _change.Click+=async(_,_)=>await Change();
        _pdf.Click+=(_,_)=>ExportPdf();
        Shown+=async(_,_)=>await Reload();
    }
    private async Task Reload()
    {
        await _parent.Run(async()=>
        {
            _detail=await _parent.Api.Get<OrdenDetalle>($"api/orders/{_id}");
            var o=_detail.Cabecera;
            _head.Text=$"ORDEN #{_id:00000}    {DisplayState(o.Estado)}    Total: {Money.Text(o.Total)}";
            _sub.Text=$"{o.Fecha:dd/MM/yyyy HH:mm}    {DisplayService(o)}    Cliente: {o.ClienteNombre??"No especificado"}    Registró: {o.CreadoPor}"+
                (string.IsNullOrWhiteSpace(o.ObservacionGeneral)?"":"    Nota: "+o.ObservacionGeneral)+
                (_detail.Cobro is null?"":"    Cuenta cancelada: "+_detail.Cobro.MetodoPago);
            _grid.DataSource=_detail.Lineas;
            Theme.Columns(_grid,"IdDetalle");
            _history.DataSource=_detail.Historial;
            Theme.Columns(_history,"IdHistorial");
            _state.Items.Clear();
            foreach(var state in NextStates(o.Estado,_parent.User.Rol))_state.Items.Add(state);
            if(_state.Items.Count>0)_state.SelectedIndex=0;
            _change.Enabled=_state.Items.Count>0;
        });
    }
    private async Task Change()
    {
        if(_state.SelectedItem is not string state)return;
        if(state=="CANCELADA"&&string.IsNullOrWhiteSpace(_reason.Text))
        {Theme.Info("Indica el motivo para anular esta orden.");return;}
        if(!Theme.Confirm($"¿Actualizar orden #{_id} a {DisplayState(state)}?"))return;
        try
        {
            await _parent.Api.Post<ServerMessage>($"api/orders/{_id}/status",new CambiarEstado{EstadoNuevo=state,Motivo=_reason.Text});
            _reason.Clear();await Reload();
        }
        catch(Exception e){Theme.Fail(e);}
    }
    private void ExportPdf()
    {
        if(_detail is null)return;
        bool ticket=_parent.User.Rol=="CAJERO";
        using var save=new SaveFileDialog{Filter="Archivo PDF (*.pdf)|*.pdf",FileName=$"{(ticket?"Ticket":"Comanda")}_Orden_{_id:00000}.pdf"};
        if(save.ShowDialog(this)!=DialogResult.OK)return;
        try
        {
            if(ticket)PdfReports.Ticket(save.FileName,_detail);
            else PdfReports.Comanda(save.FileName,_detail);
            Theme.Info("Documento PDF generado.");
        }
        catch(Exception e){Theme.Fail(e);}
    }
    internal static string DisplayState(string state)=>state switch
    {
        "REGISTRADA"=>"Registrada","EN_PREPARACION"=>"En preparación","LISTA"=>"Lista para entregar",
        "ENTREGADA"=>"Entregada","CANCELADA"=>"Anulada",_=>state
    };
    internal static string DisplayService(Orden o)=>o.TipoServicio=="MESA"?$"Mesa {o.NumeroMesa}":"Para llevar";
    private static IEnumerable<string> NextStates(string state,string role)
    {
        if(role=="COCINA")return state switch
        {
            "REGISTRADA"=>["EN_PREPARACION"],"EN_PREPARACION"=>["LISTA"],_=>[]
        };
        if(role=="MESERO"&&state=="REGISTRADA")return ["CANCELADA"];
        return [];
    }
}
