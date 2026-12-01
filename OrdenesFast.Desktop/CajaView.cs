using OrdenesFast.Contracts;

namespace OrdenesFast.Desktop;

public sealed class CajaView : UserControl
{
    private readonly MainForm _main;
    private readonly System.Windows.Forms.Timer _poll=new(){Interval=9000};
    private bool _busy;
    private readonly DataGridView _grid=Theme.Grid();
    private readonly Label _summary=Theme.Label("Órdenes en proceso",12,true,Theme.Navy);
    private readonly Button _pay=Theme.Button("Cobrar y entregar",true,185);
    private readonly Button _detail=Theme.Button("Ver detalle",false,140);
    private readonly Button _ticket=Theme.Button("Ticket PDF",false,140);
    private readonly Button _refresh=Theme.Button("Actualizar",false,125);
    public CajaView(MainForm main)
    {
        _main=main;BackColor=Theme.Surface;
        var explanation=Theme.Label("Consulta el avance de las órdenes. Caja registra el pago cuando están listas y confirma la entrega.",10,false,Theme.Muted);
        explanation.Dock=DockStyle.Top;explanation.Height=45;explanation.AutoSize=false;
        var bar=Theme.Row(66);bar.Controls.Add(_refresh);bar.Controls.Add(_detail);bar.Controls.Add(_ticket);bar.Controls.Add(_pay);
        _summary.Dock=DockStyle.Bottom;_summary.Height=52;_summary.AutoSize=false;
        Controls.Add(_grid);Controls.Add(_summary);Controls.Add(explanation);Controls.Add(bar);
        _refresh.Click+=async(_,_)=>await Reload();
        _detail.Click+=async(_,_)=>await Detail();
        _ticket.Click+=async(_,_)=>await Print();
        _pay.Click+=async(_,_)=>await Pay();
        _grid.CellDoubleClick+=async(_,_)=>await Detail();
        _grid.SelectionChanged+=(_,_)=>UpdateButtons();
        _poll.Tick+=async(_,_)=>{if(Visible&&!_busy)await Reload();};
        Load+=async(_,_)=>{_poll.Start();await Reload();};
        VisibleChanged+=(_,_)=>{if(!Visible)_poll.Stop();else if(IsHandleCreated)_poll.Start();};
    }
    private Orden? Selected=>_grid.CurrentRow?.DataBoundItem as Orden;
    private void UpdateButtons()
    {
        _pay.Enabled=Selected?.Estado=="LISTA"&&!Selected.Pagada;
        _detail.Enabled=Selected is not null;
        _ticket.Enabled=Selected is not null;
    }
    private async Task Reload()
    {
        if(_busy)return;
        _busy=true;
        try
        {
            await _main.Run(async()=>
            {
                var rows=await _main.Api.Get<List<Orden>>("api/caja/queue");
                var count=await _main.Api.Get<CajaResumen>("api/caja/resumen");
                _grid.DataSource=rows;
                Theme.Columns(_grid,"ClienteTelefono","ObservacionGeneral","Productos");
                var enProceso=rows.Count(x=>x.Estado=="REGISTRADA" || x.Estado=="EN_PREPARACION");
                _summary.Text=$"{count.Pendientes} listas para pago    {count.EntregadasHoy} entregadas hoy    {enProceso} en proceso";
                UpdateButtons();
            });
        }
        finally{_busy=false;}
    }
    private async Task Pay()
    {
        if(Selected is not Orden order || order.Estado!="LISTA")
        {Theme.Info("Selecciona una orden lista para cobrar.");return;}
        using var dialog=new PaymentForm(order.IdOrden,order.Total);
        if(dialog.ShowDialog(FindForm())!=DialogResult.OK)return;
        try
        {
            await _main.Api.Post<PagoOut>($"api/caja/orders/{order.IdOrden}/pay",dialog.Pago);
            var updated=await _main.Api.Get<OrdenDetalle>($"api/orders/{order.IdOrden}");
            var file=PdfReports.TicketAutomatico(updated);
            Theme.Info($"Cuenta cancelada y orden entregada.\nTicket guardado.");
        }
        catch(Exception e)
        {
            Theme.Fail(e);
            Theme.Info("Comprueba el estado de la orden antes de reintentar. Si el pago se registró, puedes generar el ticket desde Caja.");
        }
        await Reload();
    }
    private async Task Print()
    {
        if(Selected is not Orden selected)return;
        await _main.Run(async()=>
        {
            var data=await _main.Api.Get<OrdenDetalle>($"api/orders/{selected.IdOrden}");
            using var save=new SaveFileDialog{Filter="Documento PDF (*.pdf)|*.pdf",FileName=$"Ticket_Orden_{selected.IdOrden:00000}.pdf"};
            if(save.ShowDialog(FindForm())!=DialogResult.OK)return;
            PdfReports.Ticket(save.FileName,data);
            Theme.Info("Ticket PDF generado correctamente.");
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
    public sealed class CajaResumen
    {
        public int Pendientes { get; set; }
        public int EntregadasHoy { get; set; }
    }
}
