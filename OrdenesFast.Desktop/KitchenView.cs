using OrdenesFast.Contracts;

namespace OrdenesFast.Desktop;

public sealed class KitchenView : UserControl
{
    private readonly MainForm _main;
    private readonly System.Windows.Forms.Timer _poll = new() { Interval=9000 };
    private bool _busy;
    private readonly DataGridView _grid=Theme.Grid();
    private readonly Label _counter=Theme.Label("Órdenes pendientes de preparar",11,true,Theme.Navy);
    private readonly Button _begin=Theme.Button("Iniciar preparación",true,185);
    private readonly Button _ready=Theme.Button("Marcar lista",true,140);
    private readonly Button _detail=Theme.Button("Ver comanda",false,140);
    private readonly Button _reload=Theme.Button("Actualizar",false,120);
    public KitchenView(MainForm main)
    {
        _main=main;BackColor=Theme.Surface;
        var info=Theme.Label("Cocina administra preparación. La entrega final corresponde exclusivamente a Caja.",10,false,Theme.Muted);
        info.Dock=DockStyle.Top;info.Height=42;info.AutoSize=false;
        var bar=Theme.Row(64);bar.Controls.Add(_reload);bar.Controls.Add(_detail);bar.Controls.Add(_begin);bar.Controls.Add(_ready);
        _counter.Dock=DockStyle.Bottom;_counter.Height=50;_counter.AutoSize=false;
        Controls.Add(_grid);Controls.Add(_counter);Controls.Add(info);Controls.Add(bar);
        _reload.Click+=async(_,_)=>await Reload();
        _begin.Click+=async(_,_)=>await Change("EN_PREPARACION");
        _ready.Click+=async(_,_)=>await Change("LISTA");
        _detail.Click+=async(_,_)=>await Detail();
        _grid.CellDoubleClick+=async(_,_)=>await Detail();
        _grid.SelectionChanged+=(_,_)=>UpdateButtons();
        _poll.Tick+=async(_,_)=> { if(Visible && !_busy)await Reload(); };
        Load+=async(_,_)=> { _poll.Start();await Reload(); };
        VisibleChanged+=(_,_)=> { if(!Visible)_poll.Stop();else if(IsHandleCreated)_poll.Start(); };
    }
    private Orden? Selected=>_grid.CurrentRow?.DataBoundItem as Orden;
    private void UpdateButtons()
    {
        _begin.Enabled=Selected?.Estado=="REGISTRADA";
        _ready.Enabled=Selected?.Estado=="EN_PREPARACION";
    }
    private async Task Reload()
    {
        if(_busy)return;
        _busy=true;
        try
        {
            await _main.Run(async()=>
        {
            var rows=await _main.Api.Get<List<Orden>>("api/kitchen/queue");
            _grid.DataSource=rows;
            Theme.Columns(_grid,"ClienteTelefono","ObservacionGeneral","Productos");
            _counter.Text=$"{rows.Count(x=>x.Estado=="REGISTRADA")} por iniciar      {rows.Count(x=>x.Estado=="EN_PREPARACION")} en preparación      {rows.Count(x=>x.Estado=="LISTA")} listas";
            UpdateButtons();
            });
        }
        finally { _busy=false; }
    }
    private async Task Change(string target)
    {
        var selected=Selected;
        if(selected is null)return;
        if(!Theme.Confirm($"¿Actualizar orden #{selected.IdOrden} a {OrderDetailForm.DisplayState(target)}?"))return;
        await _main.Run(async()=>
        {
            await _main.Api.Post<ServerMessage>($"api/orders/{selected.IdOrden}/status",new CambiarEstado{EstadoNuevo=target});
            Theme.Info($"Orden #{selected.IdOrden} actualizada.");
            await Reload();
        });
    }
    private async Task Detail()
    {
        if(Selected is not Orden selected){Theme.Info("Selecciona una orden.");return;}
        using var detail=new OrderDetailForm(_main,selected.IdOrden);
        detail.ShowDialog(FindForm());
        await Reload();
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing){_poll.Stop();_poll.Dispose();}
        base.Dispose(disposing);
    }
}
