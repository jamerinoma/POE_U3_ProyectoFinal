using OrdenesFast.Contracts;

namespace OrdenesFast.Desktop;

public sealed class PaymentForm : Form
{
    private readonly ComboBox _method=Theme.Combo(245);
    private readonly NumericUpDown _received=new()
    {
        DecimalPlaces=2,Increment=1,Minimum=0,Maximum=9999999.99m,
        ThousandsSeparator=true,Width=245,Font=Theme.Font(12)
    };
    private readonly Label _change=Theme.Label("Cambio: $0.00",14,true,Theme.Green);
    private readonly Button _confirm=Theme.Button("Confirmar pago y entrega",true,245);
    private readonly decimal _total;
    public PagoIn Pago=>new(){MetodoPago=_method.SelectedItem?.ToString()??"EFECTIVO",MontoRecibido=_received.Value};

    public PaymentForm(int number,decimal total)
    {
        _total=total;
        Text=$"Caja | Orden #{number:00000}";
        Width=470;Height=445;MinimumSize=new Size(470,445);MaximumSize=new Size(470,445);
        FormBorderStyle=FormBorderStyle.FixedDialog;StartPosition=FormStartPosition.CenterParent;
        MinimizeBox=false;MaximizeBox=false;BackColor=Theme.Surface;Font=Theme.Font();
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=8,Padding=new Padding(26,16,26,18)};
        foreach(var height in new[]{48,42,37,44,37,45,42,61})layout.RowStyles.Add(new RowStyle(SizeType.Absolute,height));
        Controls.Add(layout);
        var title=Theme.Label($"Orden #{number:00000}     Total a pagar: {Money.Text(total)}",15,true,Theme.Navy);
        title.Dock=DockStyle.Fill;title.TextAlign=ContentAlignment.MiddleLeft;title.AutoSize=false;
        layout.Controls.Add(title,0,0);
        layout.Controls.Add(Theme.Label("Medio de pago",10,true),0,1);
        _method.Items.AddRange(["EFECTIVO","TARJETA"]);
        _method.SelectedIndex=0;_method.Dock=DockStyle.Left;layout.Controls.Add(_method,0,2);
        layout.Controls.Add(Theme.Label("Monto recibido",10,true),0,3);
        _received.Value=total;_received.Dock=DockStyle.Left;layout.Controls.Add(_received,0,4);
        _change.Dock=DockStyle.Fill;_change.AutoSize=false;_change.TextAlign=ContentAlignment.MiddleLeft;
        layout.Controls.Add(_change,0,5);
        var note=Theme.Label("Registro interno. No genera factura fiscal.",9,false,Theme.Muted);
        note.AutoSize=false;note.Dock=DockStyle.Fill;layout.Controls.Add(note,0,6);
        _confirm.Dock=DockStyle.Fill;layout.Controls.Add(_confirm,0,7);
        _method.SelectedIndexChanged+=(_,_)=>RefreshAmount();
        _received.ValueChanged+=(_,_)=>RefreshAmount();
        _confirm.Click+=(_,_)=>
        {
            if(_received.Value<_total){Theme.Info("El importe recibido no cubre el total de la orden.");return;}
            if(Pago.MetodoPago=="TARJETA" && _received.Value!=_total)
            {Theme.Info("Para tarjeta, el importe debe coincidir con el total.");return;}
            if(!Theme.Confirm($"¿Registrar el pago de {Money.Text(_total)} y entregar la orden?"))return;
            DialogResult=DialogResult.OK;Close();
        };
        RefreshAmount();
    }
    private void RefreshAmount()
    {
        bool card=_method.SelectedItem?.ToString()=="TARJETA";
        if(card)_received.Value=_total;
        _received.Enabled=!card;
        _change.Text=card?"Cambio: $0.00":$"Cambio: {Money.Text(Math.Max(0m,_received.Value-_total))}";
        _confirm.Enabled=card || _received.Value>=_total;
    }
}
