using OrdenesFast.Contracts;

namespace OrdenesFast.Desktop;

public sealed class ReportsView:UserControl
{
    private readonly MainForm _main;
    private readonly DateTimePicker _from=new(){Format=DateTimePickerFormat.Short,Width=120,Value=DateTime.Today.AddDays(-6)};
    private readonly DateTimePicker _to=new(){Format=DateTimePickerFormat.Short,Width=120,Value=DateTime.Today};
    private readonly DataGridView _grid=Theme.Grid();
    private readonly Label _total=Theme.Label("Selecciona un intervalo y consulta las órdenes.",11,false,Theme.Muted);
    private List<ReporteFila> _results=[];
    public ReportsView(MainForm main)
    {
        _main=main;BackColor=Theme.Surface;
        var bar=Theme.Row(60);bar.Controls.Add(Theme.Label("Desde",10,true));bar.Controls.Add(_from);
        bar.Controls.Add(Theme.Label("Hasta",10,true));bar.Controls.Add(_to);
        var refresh=Theme.Button("Consultar",true,135);var pdf=Theme.Button("Exportar PDF",false,160);
        bar.Controls.Add(refresh);bar.Controls.Add(pdf);
        var heading=Theme.Label("Resumen operativo por día, estado y servicio. Los cobros se gestionan desde Caja.",10,false,Theme.Muted);
        heading.Dock=DockStyle.Top;heading.Height=42;heading.AutoSize=false;
        _total.Dock=DockStyle.Bottom;_total.AutoSize=false;_total.Height=50;
        Controls.Add(_grid);Controls.Add(_total);Controls.Add(heading);Controls.Add(bar);
        refresh.Click+=async (_,_)=>await RefreshDataAsync();
        pdf.Click+=(_,_)=>Export();Load+=async (_,_)=>await RefreshDataAsync();
    }
    private async Task RefreshDataAsync()
    {
        if(_from.Value.Date>_to.Value.Date){Theme.Info("La fecha inicial debe ser anterior o igual a la fecha final.");return;}
        await _main.Run(async()=>
        {
            string query=$"api/reports/orders?desde={_from.Value:yyyy-MM-dd}&hasta={_to.Value:yyyy-MM-dd}";
            _results=await _main.Api.Get<List<ReporteFila>>(query);
            _grid.DataSource=_results;Theme.Columns(_grid);
            _total.Text=$"Resumen: {_results.Sum(x=>x.Ordenes)} órdenes    {_results.Sum(x=>x.Unidades)} unidades    {_results.Count} agrupaciones";
        });
    }
    private void Export()
    {
        if(_results.Count==0){Theme.Info("Consulta un rango con datos antes de exportar.");return;}
        using var dialog=new SaveFileDialog{Filter="Archivo PDF (*.pdf)|*.pdf",FileName=$"OrdenesFast_Reporte_{_from.Value:yyyyMMdd}_{_to.Value:yyyyMMdd}.pdf"};
        if(dialog.ShowDialog(this)!=DialogResult.OK)return;
        try{PdfReports.Operativo(dialog.FileName,_from.Value,_to.Value,_results);Theme.Info("Reporte PDF generado.");}
        catch(Exception e){Theme.Fail(e);}
    }
}
