using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using OrdenesFast.Contracts;

namespace OrdenesFast.Desktop;

public static class PdfReports
{
    private static Document Begin(string title, string subtitle)
    {
        var doc = new Document();
        doc.Info.Title = title;
        var section = doc.AddSection();
        section.PageSetup.TopMargin = Unit.FromCentimeter(1.8);
        section.PageSetup.BottomMargin = Unit.FromCentimeter(1.7);
        section.PageSetup.LeftMargin = Unit.FromCentimeter(2);
        section.PageSetup.RightMargin = Unit.FromCentimeter(2);
        var normal = doc.Styles["Normal"];
        if (normal is not null) { normal.Font.Name = "Arial"; normal.Font.Size = 10; }
        var tag = section.AddParagraph("ORDENESFAST  /  CONTROL DE ÓRDENES");
        tag.Format.Font.Size = 9; tag.Format.Font.Color = Colors.DarkSlateGray; tag.Format.SpaceAfter = Unit.FromCentimeter(0.35);
        var h = section.AddParagraph(title);
        h.Format.Font.Name = "Arial"; h.Format.Font.Bold = true; h.Format.Font.Size = 18; h.Format.Font.Color = Colors.DarkBlue;
        h.Format.SpaceAfter = Unit.FromCentimeter(0.25);
        var sub = section.AddParagraph(subtitle); sub.Format.Font.Color = Colors.Gray;
        sub.Format.SpaceAfter = Unit.FromCentimeter(0.5);
        var foot = section.Footers.Primary.AddParagraph("Documento de control interno    No es factura fiscal");
        foot.Format.Font.Size = 8; foot.Format.Font.Color = Colors.Gray; foot.Format.Alignment = ParagraphAlignment.Center;
        return doc;
    }
    private static Table Table(Section section, params (string title, string width)[] cols)
    {
        var table = section.AddTable();
        table.Borders.Color = Colors.LightGray; table.Borders.Width = 0.35;
        foreach (var c in cols) table.AddColumn(Unit.FromCentimeter(double.Parse(c.width, System.Globalization.CultureInfo.InvariantCulture)));
        var head = table.AddRow(); head.Shading.Color = Colors.LightSteelBlue;
        for (int i = 0; i < cols.Length; i++)
        {
            var p = head.Cells[i].AddParagraph(cols[i].title); p.Format.Font.Bold = true;
            head.Cells[i].VerticalAlignment = VerticalAlignment.Center;
        }
        return table;
    }
    private static void Add(Table t, params string[] values)
    {
        var row = t.AddRow(); for (int i = 0; i < values.Length; i++) row.Cells[i].AddParagraph(values[i]);
    }
    private static void Save(Document doc, string path)
    {
        var renderer = new PdfDocumentRenderer { Document = doc }; renderer.RenderDocument(); renderer.Save(path);
    }
    public static void Comanda(string file, OrdenDetalle data)
    {
        var o = data.Cabecera;
        var doc = Begin($"Comanda #{o.IdOrden:00000}", $"{o.Fecha:dd/MM/yyyy HH:mm}      {OrderDetailForm.DisplayService(o)}      {OrderDetailForm.DisplayState(o.Estado)}");
        var section = doc.Sections[0];
        section.AddParagraph("Cliente: " + (string.IsNullOrWhiteSpace(o.ClienteNombre) ? "No especificado" : o.ClienteNombre));
        section.AddParagraph("Registró: " + o.CreadoPor);
        if (!string.IsNullOrWhiteSpace(o.ObservacionGeneral)) section.AddParagraph("Observación general: " + o.ObservacionGeneral);
        section.AddParagraph(" ");
        var t = Table(section, ("Producto", "7.5"), ("Cant.", "2"), ("Observaciones", "6.6"));
        foreach (var line in data.Lineas) Add(t, line.Producto, line.Cantidad.ToString(), line.Observacion ?? "");
        section.AddParagraph(" "); section.AddParagraph($"Total de unidades: {data.Lineas.Sum(x => x.Cantidad)}");
        section.AddParagraph("Estado actual: " + OrderDetailForm.DisplayState(o.Estado));
        Save(doc, file);
    }
    public static void Operativo(string file, DateTime from, DateTime to, List<ReporteFila> data)
    {
        var doc = Begin("Reporte operativo", $"Período: {from:dd/MM/yyyy} al {to:dd/MM/yyyy}");
        var s = doc.Sections[0];
        s.AddParagraph($"Órdenes: {data.Sum(x => x.Ordenes)}    |    Unidades: {data.Sum(x => x.Unidades)}");
        s.AddParagraph(" ");
        var t = Table(s, ("Fecha", "3"), ("Estado", "4.4"), ("Servicio", "4"), ("Órdenes", "2.4"), ("Unidades", "2.3"));
        foreach (var row in data) Add(t, row.Dia.ToString("dd/MM/yyyy"), OrderDetailForm.DisplayState(row.Estado),
            row.TipoServicio == "MESA" ? "Mesa" : "Para llevar", row.Ordenes.ToString(), row.Unidades.ToString());
        s.AddParagraph(" "); s.AddParagraph("Nota: los indicadores corresponden exclusivamente a las órdenes registradas en el prototipo.");
        Save(doc, file);
    }
    public static string TicketAutomatico(OrdenDetalle data)
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "OrdenesFast", "Tickets");
        Directory.CreateDirectory(path);
        var file = Path.Combine(path, $"Ticket_Orden_{data.Cabecera.IdOrden:00000}.pdf");
        Ticket(file, data);
        return file;
    }
    public static void Ticket(string file, OrdenDetalle data)
    {
        var o = data.Cabecera;
        var doc = new Document();
        doc.Info.Title = $"Ticket Orden {o.IdOrden:00000}";
        var section = doc.AddSection();
        section.PageSetup.PageWidth = Unit.FromCentimeter(8);
        section.PageSetup.PageHeight = Unit.FromCentimeter(Math.Min(30, Math.Max(17, 12 + data.Lineas.Count * 0.72)));
        section.PageSetup.LeftMargin = Unit.FromCentimeter(0.65);
        section.PageSetup.RightMargin = Unit.FromCentimeter(0.65);
        section.PageSetup.TopMargin = Unit.FromCentimeter(0.65);
        section.PageSetup.BottomMargin = Unit.FromCentimeter(0.65);
        if (doc.Styles["Normal"] is { } style) { style.Font.Name = "Arial"; style.Font.Size = 8.5; }
        var title = section.AddParagraph("ORDENESFAST");
        title.Format.Alignment = ParagraphAlignment.Center;
        title.Format.Font.Bold = true; title.Format.Font.Size = 14;
        var subtitle = section.AddParagraph(o.Estado == "CANCELADA" ? "ORDEN ANULADA" : data.Cobro is null ? "PRECUENTA  -  PENDIENTE" : "CUENTA CANCELADA");
        subtitle.Format.Alignment = ParagraphAlignment.Center;
        subtitle.Format.Font.Bold = true; subtitle.Format.Font.Size = 10;
        section.AddParagraph($"Orden: {o.IdOrden:00000}");
        section.AddParagraph($"Fecha: {o.Fecha:dd/MM/yyyy HH:mm}");
        section.AddParagraph($"Servicio: {OrderDetailForm.DisplayService(o)}");
        section.AddParagraph($"Estado de orden: {OrderDetailForm.DisplayState(o.Estado)}");
        if (!string.IsNullOrWhiteSpace(o.ClienteNombre)) section.AddParagraph("Cliente: " + o.ClienteNombre);
        section.AddParagraph("----------------------------------");
        foreach (var line in data.Lineas)
        {
            section.AddParagraph(line.Producto);
            var lineTotal = line.Cantidad * line.PrecioUnitario;
            section.AddParagraph($"{line.Cantidad} x {Money.Text(line.PrecioUnitario)}       {Money.Text(lineTotal)}");
            if (!string.IsNullOrWhiteSpace(line.Observacion)) section.AddParagraph("Nota: " + line.Observacion);
        }
        section.AddParagraph("----------------------------------");
        var total = section.AddParagraph($"TOTAL: {Money.Text(o.Total)}");
        total.Format.Font.Bold = true; total.Format.Font.Size = 12;
        if (data.Cobro is { } cobro)
        {
            section.AddParagraph("Método: " + (cobro.MetodoPago == "EFECTIVO" ? "Efectivo" : "Tarjeta"));
            section.AddParagraph($"Recibido: {Money.Text(cobro.MontoRecibido)}");
            section.AddParagraph($"Cambio: {Money.Text(cobro.Cambio)}");
            section.AddParagraph($"Pago: {cobro.Fecha:dd/MM/yyyy HH:mm}");
            section.AddParagraph("Atendió: " + cobro.Cajero);
        }
        else section.AddParagraph("Pago pendiente");
        section.AddParagraph("----------------------------------");
        var note = section.AddParagraph("Comprobante interno. No es factura ni comprobante fiscal.");
        note.Format.Alignment = ParagraphAlignment.Center;
        note.Format.Font.Size = 8;
        Save(doc, file);
    }

}
