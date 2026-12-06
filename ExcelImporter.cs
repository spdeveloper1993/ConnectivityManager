using System.Globalization;
using System.Text.RegularExpressions;
using ClosedXML.Excel;

namespace ConnectivityManager;

/// <summary>
/// Columns: Site Group | Site Name | Location | Status | Remarks | Connection Type |
///          Hostname | IP Address | Username | Password
/// Site Group is only filled on the first row of each group, so it is carried forward.
/// </summary>
public static class ExcelImporter
{
    public static List<ServerEntry> Import(string path)
    {
        var list = new List<ServerEntry>();
        using var wb = new XLWorkbook(path);
        var ws = wb.Worksheets.First();
        string group = "";

        foreach (var row in ws.RowsUsed().Skip(1))
        {
            string S(int c)
            {
                var cell = row.Cell(c);
                if (cell.DataType == XLDataType.Number)      // avoid 1.23457E+06 style text
                {
                    var d = cell.GetDouble();
                    return d == Math.Floor(d) ? d.ToString("0", CultureInfo.InvariantCulture)
                                              : d.ToString("R", CultureInfo.InvariantCulture);
                }
                return cell.GetString().Trim();
            }

            if (S(1) != "") group = S(1);
            if (S(2) == "") continue;

            var type = S(6).Equals("URL", StringComparison.OrdinalIgnoreCase) ? ConnType.URL : ConnType.RDP;
            var addr = S(8);
            if (type == ConnType.URL)
            {
                addr = Regex.Replace(addr, @"^(https?):[\\/]+", "$1://", RegexOptions.IgnoreCase);
                if (!addr.StartsWith("http", StringComparison.OrdinalIgnoreCase)) addr = "https://" + addr;
            }

            list.Add(new ServerEntry
            {
                Group = group,
                Site = S(2),
                Location = S(3),
                Role = S(5),
                Type = type,
                HostName = S(7),
                Address = addr,
                UserName = S(9),
                Password = S(10)
            });
        }
        return list;
    }

    static readonly string[] Headers =
        { "Site Group", "Site Name", "Location", "Status", "Remarks", "Connection Type",
          "Hostname", "IP Address", "Username", "Password" };

    /// <summary>Writes a ready-to-import template with example rows (first sheet) and an Instructions sheet.</summary>
    public static void WriteSample(string path)
    {
        string[][] rows =
        {
            new[] { "Hospital Group A", "City Hospital", "Main Building", "Live", "PACS Server", "RDP", "CH-PACS01", "192.168.10.11", @"CITYHOSP\pacsadmin", "ChangeMe#123" },
            new[] { "",                 "City Hospital", "Main Building", "Live", "EIS Server",  "RDP", "CH-EIS01",  "192.168.10.12", "administrator",       "ChangeMe#123" },
            new[] { "",                 "City Hospital", "Server Room",   "Live", "ILO",         "URL", "CH-ILO01",  "https://192.168.10.50", "admin",       "ChangeMe#123" },
            new[] { "",                 "North Clinic",  "Radiology",     "Live", "PACS Server", "RDP", "NC-PACS01", "192.168.20.11:3390", "pacsadmin",    "ChangeMe#123" },
            new[] { "Hospital Group B", "Lakeside Hospital", "Block C",   "Test", "PACS Server", "RDP", "LH-PACS01", "10.20.30.40", "pacsadmin",           "ChangeMe#123" },
            new[] { "",                 "Lakeside Hospital", "Block C",   "Live", "Web Viewer",  "URL", "LH-WEB01",  "https://viewer.example.com", "",       "" },
        };

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Servers");
        for (int c = 0; c < Headers.Length; c++) ws.Cell(1, c + 1).Value = Headers[c];
        for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < rows[r].Length; c++)
                ws.Cell(r + 2, c + 1).SetValue(rows[r][c]);      // stored as text, so IPs/ports stay exact

        var head = ws.Range(1, 1, 1, Headers.Length);
        head.Style.Font.Bold = true;
        head.Style.Font.FontColor = XLColor.White;
        head.Style.Fill.BackgroundColor = XLColor.FromHtml("#1F5FAD");
        ws.SheetView.FreezeRows(1);
        ws.Range(1, 1, rows.Length + 1, Headers.Length).SetAutoFilter();
        ws.Column(6).Style.Fill.BackgroundColor = XLColor.FromHtml("#EAF2FB");
        ws.Columns().AdjustToContents();

        var help = wb.Worksheets.Add("Instructions");
        string[] lines =
        {
            "How to fill in this file for Connectivity Manager",
            "",
            "Only the FIRST sheet (Servers) is imported. Keep the header row; one row per server or web page.",
            "Site Group - fill it on the first row of each group only; rows below inherit it until the next group.",
            "Site Name - required. Rows with an empty Site Name are skipped.",
            "Location, Status - shown for reference.",
            "Remarks - the server's role (PACS Server, EIS Server, ILO ...). It becomes the name shown on the tile.",
            "Connection Type - RDP for remote desktop, URL for a web page.",
            "Hostname - the server's name.",
            "IP Address - for RDP an IP or host, optionally with :port (e.g. 192.168.20.11:3390). For URL the web address.",
            "Username / Password - used to sign in automatically. Leave blank to be asked on connect.",
            "",
            "Then in Connectivity Manager: File > Import from Excel... and pick this file.",
            "After import the list is stored encrypted for your Windows user - delete or protect this file, it holds passwords.",
        };
        for (int i = 0; i < lines.Length; i++) help.Cell(i + 1, 1).Value = lines[i];
        help.Cell(1, 1).Style.Font.Bold = true;
        help.Cell(1, 1).Style.Font.FontSize = 14;
        help.Column(1).Width = 110;

        wb.Worksheet(1).SetTabActive();
        wb.SaveAs(path);
    }
}
