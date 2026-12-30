using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.Linq;
using System.Threading;

namespace GlucoPC
{
    /// <summary>A landscape page at 150 dpi: Letter (11 x 8.5 in) or A4 (297 x 210 mm), half-inch margins, the footer's room
    /// reserved before anything else is laid out.</summary>
    sealed class PageGeo
    {
        public const int Dpi = 150, Margin = 75;
        /// <summary>The QR code with its quiet zone: the size of the earlier report footer's (84 card units on a 1000-unit
        /// wide page fitted to the paper: about 62.5 pt, 130 px here).</summary>
        public const int QrPx = 130;
        /// <summary>Footer text: about 18 % smaller than the earlier report footer (8.5 pt note and 9.75 pt link there).</summary>
        public const float FootScale = 0.82f, NotePt = 8.5f * FootScale, SitePt = 9.75f * FootScale;
        public readonly int W, H;
        public readonly bool Letter;
        public PageGeo(bool letter) { Letter = letter; W = letter ? 1650 : 1754; H = letter ? 1275 : 1240; }
        /// <summary>The QR code as drawn: whole pixels a module (rounded down, as the earlier footer did: about the same printed size).</summary>
        public static readonly int QrPxModule = Math.Max(1, QrPx / (QrCode.Encode(Legal.Site).GetLength(0) + 8));
        public static int QrSide { get { return QrPxModule * (QrCode.Encode(Legal.Site).GetLength(0) + 8); } }
        public int FootH { get { return Math.Max(QrPx, QrSide); } }
        /// <summary>Top of the footer (its rule).</summary>
        public int FootTop { get { return H - Margin - FootH - 16; } }
        /// <summary>The lowest point content may reach.</summary>
        public int ContentBottom { get { return FootTop - 18; } }
        public int ContentW { get { return W - 2 * Margin; } }
    }

    /// <summary>Print colours and fonts, fixed (never the app's theme): black on white, readable when printed in grey.</summary>
    static class PagePaint
    {
        public static readonly Color Ink = Color.FromArgb(17, 24, 39), Dim = Color.FromArgb(71, 85, 105), Accent = Color.FromArgb(21, 94, 168),
            Rule = Color.FromArgb(203, 213, 225), Tile = Color.FromArgb(239, 243, 248), Head = Color.FromArgb(219, 230, 243), Stripe = Color.FromArgb(243, 246, 250),
            VeryLow = Draw.VeryLowColor, VeryHigh = Draw.VeryHighColor;
        public const string FontName = "Segoe UI";
        public static Font F(float pt, bool bold = false) { return new Font(FontName, pt, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point); }
        public static readonly StringFormat Typo = StringFormat.GenericTypographic;
        /// <summary>A small picture at the page's 150 dpi for measuring text (its resolution is set before any drawing surface
        /// is made from it, so measurements match the page).</summary>
        public static Bitmap MeasureBitmap() { var b = new Bitmap(10, 10); b.SetResolution(PageGeo.Dpi, PageGeo.Dpi); return b; }
        public static Graphics Measure(Bitmap b) { var g = Graphics.FromImage(b); g.TextRenderingHint = TextRenderingHint.AntiAlias; return g; }
    }

    /// <summary>One page of a preview revision: what it shows, and which part of a multi-page section it is.</summary>
    sealed class PageSpec
    {
        public string Kind; // stats, history, agp, report, table, raw, glossary
        public int Part, Parts;
        public string Title;
        /// <summary>A Doctor Visit Report chart page: its picture in ExportDoc.Charts (-1: the Reports card export's own).</summary>
        public int Chart = -1;
    }

    /// <summary>A Reports card chart on the Doctor Visit Report: its view, its name and the card's picture of it.</summary>
    sealed class VisitChart
    {
        public int View;
        public string Name;
        public Bitmap Body;
        /// <summary>The chart's data (heading row first) when Include data is ticked, else null; laid out in Grid.</summary>
        public List<string[]> Table;
        public GridLayout Grid;
        /// <summary>GLO-01: its page says the target range is invalid.</summary>
        public bool TargetInvalid;
        /// <summary>VC-04: why the chart could not be drawn for this period (its page says so; no picture, no table), else null.</summary>
        public string Reason;
    }

    /// <summary>One preview revision: the pages a fixed snapshot and fixed options give. The preview, the PDF and the
    /// printout all draw these pages with Render, so they always agree. Drawing is local and bounded: one page at a time,
    /// from figures worked out when the revision was made.</summary>
    sealed class ExportDoc : IDisposable
    {
        public ExportKind Kind;
        public ExportOptions Options;
        public ExportData Data;
        public ExportPeriod Period, PrevPeriod;
        public Stats Cur, Prev;
        public List<CompareRow> Comparison;
        public Calc.AgpResult Agp;
        /// <summary>AGP-01: the AGP's data table (Include data under AGP), from Agp; null when not asked for or empty.</summary>
        public List<string[]> AgpTable;
        public GridLayout AgpGrid;
        public List<GlucoseValue> RawRows;
        public List<PageSpec> Pages = new List<PageSpec>();
        /// <summary>Why nothing can be exported (translated), or null.</summary>
        public string Error;
        public PageGeo Geo;
        /// <summary>Reports card: the report's name, its graph (drawn by the dashboard, from the report's own snapshot) and
        /// its derived table (null for the reading lists, which are the Raw readings pages).</summary>
        public string ReportName;
        public int ReportView = -1;
        public Bitmap ReportBody;
        public List<string[]> ReportTable;
        /// <summary>Doctor Visit Report: the Reports charts ticked, in order (null when none).</summary>
        public List<VisitChart> Charts;
        public RawLayout Raw;
        public GridLayout Table;
        public GlossaryLayout Gloss;
        /// <summary>The header's left part: "GlucoWin / Doctor Visit Report" or "GlucoWin / Dashboard".</summary>
        public string DocTitle;
        /// <summary>The date line of the report period, and the byline height worked out once.</summary>
        public string PeriodText, TargetText;
        /// <summary>Why the preview is out of date (a short code), or null.</summary>
        public string Stale;
        /// <summary>VR-02: the dialog's options revision this document was built for (output only from the current one).</summary>
        public int Revision;
        readonly object renderLock = new object();
        int bylineH = -1;
        bool compareApart;

        public int Count { get { return Pages.Count; } }

        // ------------------------------------------------------------------ building

        /// <summary>Lays out the pages for the options. data, period, figures and (Reports card) the report parts are set first.</summary>
        public void Plan()
        {
            Pages.Clear();
            compareApart = false;
            Geo = new PageGeo(Options.Letter);
            var ci = Data.Culture;
            TargetText = I18n.T("Target {0}", Gl.FmtEdge(Data.TargetMin, Data.Mmol) + "\u2013" + Gl.FmtEdge(Data.TargetMax, Data.Mmol) + " " + Gl.Unit(Data.Mmol));
            if (!BylineTarget) TargetText = I18n.T("Invalid target range");
            PeriodText = Period == null ? "" : Period.Label(ci, Data.Local) + (Period.Partial ? " " + I18n.T("(today, partial)") : "");
            DocTitle = Kind == ExportKind.Visit ? I18n.T("Doctor Visit Report") : I18n.T("Dashboard");
            if (Error != null) return;
            switch (Kind)
            {
                case ExportKind.Visit:
                    if (!Options.AnySection) { Error = I18n.T("Choose at least one report section to continue."); return; }
                    if (Options.Stats) Add("stats", I18n.T("Statistics"));
                    // VR-04: when the summary and the comparison do not both fit under the header, the comparison gets its own page
                    if (Options.Stats && Options.CompareOn && Need("stats") > Geo.ContentBottom - BodyTop(false))
                    {
                        compareApart = true;
                        Add("compare", I18n.T("Compare previous period"));
                    }
                    if (Options.History) Add("history", I18n.T("History"));
                    if (Options.Agp) Add("agp", I18n.T("Daily patterns (AGP)"));
                    // AGP-01: its table right after it, laid out like the charts' tables
                    AgpGrid = Options.Agp && AgpTable != null && AgpTable.Count > 1 ? new GridLayout(AgpTable, Geo, BodyTop(false), 5, true) : null;
                    if (AgpGrid != null)
                        for (int i = 0; i < AgpGrid.Count; i++) Pages.Add(new PageSpec { Kind = "agptable", Part = i, Parts = AgpGrid.Count, Title = I18n.T("{0}: data", I18n.T("Daily patterns (AGP)")) });
                    if (Charts != null)
                        for (int c = 0; c < Charts.Count; c++)
                        {
                            var ch = Charts[c];
                            Pages.Add(new PageSpec { Kind = "report", Part = 0, Parts = 1, Title = ch.Name, Chart = c });
                            // Include data: the chart's table right after it, as the Reports card's own export lays it out
                            ch.Grid = ch.Table != null ? new GridLayout(ch.Table, Geo, BodyTop(false), ch.View) : null;
                            if (ch.Grid != null)
                                for (int i = 0; i < ch.Grid.Count; i++) Pages.Add(new PageSpec { Kind = "table", Part = i, Parts = ch.Grid.Count, Title = I18n.T("{0}: data", ch.Name), Chart = c });
                        }
                    break;
                case ExportKind.History: Add("history", I18n.T("History")); break;
                case ExportKind.Statistics: Add("stats", I18n.T("Statistics")); break;
                case ExportKind.Report:
                    Add("report", ReportName);
                    if (ReportTable != null && ReportTable.Count > 1)
                    {
                        Table = new GridLayout(ReportTable, Geo, BodyTop(false), ReportView);
                        for (int i = 0; i < Table.Count; i++) Pages.Add(new PageSpec { Kind = "table", Part = i, Parts = Table.Count, Title = I18n.T("{0}: data", ReportName) });
                    }
                    break;
            }
            if (Options.Raw)
            {
                Raw = new RawLayout(RawRows ?? new List<GlucoseValue>(), Data, Geo, BodyTop(false));
                int n = Math.Max(1, Raw.Count);
                for (int i = 0; i < n; i++) Pages.Add(new PageSpec { Kind = "raw", Part = i, Parts = n, Title = I18n.T("Raw readings") });
            }
            if (Options.Glossary)
            {
                // GLO-01: the terms the pages planned above print, recomputed on every revision
                Gloss = new GlossaryLayout(ExportGlossary.For(UsedConcepts(), Data.Mmol), Geo, BodyTop(true));
                for (int i = 0; i < Gloss.Count; i++) Pages.Add(new PageSpec { Kind = "glossary", Part = i, Parts = Gloss.Count, Title = I18n.T("Glossary") });
            }
            // VR-04: the header (title, name, period, warning) must leave each page room for its content. A name too long for
            // that blocks this revision with a way out (shorten it, or hide it); it is never cut, replaced or squeezed.
            if (!Fits())
            {
                Pages.Clear();
                Error = Data.Target != null && Data.Target.Multi ? I18n.T(NameHideKey) : I18n.T(NameShortenKey);
            }
        }

        internal const string NameShortenKey = "The name is too long to fit on the report pages. Shorten it to print or save the PDF.";
        internal const string NameHideKey = "The person's name is too long to fit on the report pages. Tick \"Hide person’s name\" to print or save the PDF.";

        /// <summary>Every planned page has the room its content needs under the header.</summary>
        bool Fits()
        {
            if (Raw != null && !Raw.Fits) return false;
            if (Table != null && !Table.Fits) return false;
            if (Charts != null && Charts.Any(c => c.Grid != null && !c.Grid.Fits)) return false;
            if (AgpGrid != null && !AgpGrid.Fits) return false;
            int avail = Geo.ContentBottom - BodyTop(false);
            foreach (var k in Pages.Select(p => p.Kind).Distinct())
                if (k != "glossary" && k != "raw" && k != "table" && avail < Need(k)) return false;
            return true;
        }

        /// <summary>The smallest plotting area a graph may get (2 inches at 150 dpi): axes, labels and lines stay readable.</summary>
        public const int MinPlot = 300;

        /// <summary>The room (px) a page kind's content needs below the header: the statistics as laid out, a graph's heading
        /// and caption around MinPlot, a table's or the raw readings' heading and minimum rows.</summary>
        public int Need(string kind)
        {
            switch (kind)
            {
                case "raw": return Raw != null ? Raw.Need : 0;
                case "table": return Table != null ? Table.Need : 0;
                case "glossary": return 0;
                case "report": return MinPlot;
            }
            using (var bmp = PagePaint.MeasureBitmap()) using (var g = PagePaint.Measure(bmp))
            using (var fh = PagePaint.F(13f, true)) using (var f = PagePaint.F(10f))
            {
                switch (kind)
                {
                    case "stats": return (int)Math.Ceiling(DrawStats(g, new Rectangle(PageGeo.Margin, 0, Geo.ContentW, 100000)));
                    case "compare": return (int)Math.Ceiling(DrawComparePage(g, new Rectangle(PageGeo.Margin, 0, Geo.ContentW, 100000)));
                    case "history": return (int)Math.Ceiling(fh.GetHeight(g) + 20 + f.GetHeight(g) * 2 + 8 + 10) + MinPlot;
                    case "agp": return (int)Math.Ceiling(fh.GetHeight(g) + 20 + f.GetHeight(g) * 3 + 8 + 10) + MinPlot;
                }
            }
            return 0;
        }

        /// <summary>The first page with data (not the glossary), where the history warning is shown; -1 when none.</summary>
        public int FirstDataPage { get { return Pages.FindIndex(p => p.Kind != "glossary"); } }

        /// <summary>Where a page's parts are (for checks): title, byline, warning (empty when not on this page), body, footer.</summary>
        public sealed class PageBox { public Rectangle Title, Byline, Warning, Body; public int FootTop; }

        public PageBox Bounds(int i, bool warnHere)
        {
            bool gl = Pages[i].Kind == "glossary";
            var b = new PageBox { FootTop = Geo.FootTop };
            using (var bmp = PagePaint.MeasureBitmap()) using (var g = PagePaint.Measure(bmp)) using (var ft = PagePaint.F(20f, true))
                b.Title = new Rectangle(PageGeo.Margin, TitleY, Geo.ContentW, (int)Math.Ceiling(ft.GetHeight(g)));
            if (!gl) b.Byline = new Rectangle(PageGeo.Margin, BylineY, Geo.ContentW, BylineHeight());
            if (!gl && warnHere && WarnHeight() > 0) b.Warning = WarnRect();
            int top = BodyTop(gl);
            b.Body = new Rectangle(PageGeo.Margin, top, Geo.ContentW, Geo.ContentBottom - top);
            return b;
        }

        void Add(string kind, string title) { Pages.Add(new PageSpec { Kind = kind, Part = 0, Parts = 1, Title = title }); }

        // ------------------------------------------------------------------ the page template

        const int HeadY = PageGeo.Margin, TitleY = PageGeo.Margin + 46, BylineY = PageGeo.Margin + 104;

        /// <summary>Where a page's content starts: under the title, and under the byline except on the glossary.</summary>
        public int BodyTop(bool glossary)
        {
            if (glossary) return BylineY + 6;
            int w = WarnHeight();
            // VR-03: the warning's room is kept on every data page, so the pages are the same whichever one shows it
            return BylineY + BylineHeight() + 22 + (w > 0 ? w + 18 : 0);
        }

        // ------------------------------------------------------------------ VR-03: the selected history's warning

        int warnH = -1;
        const int WarnPad = 14, WarnBar = 8;

        /// <summary>The warning box's height (0 when the history has nothing to warn about).</summary>
        int WarnHeight()
        {
            if (warnH >= 0) return warnH;
            var w = Data == null ? null : Data.Warning;
            if (w == null || w.Kind == ExportWarningKind.None) return warnH = 0;
            using (var bmp = PagePaint.MeasureBitmap()) using (var g = PagePaint.Measure(bmp)) using (var f = PagePaint.F(11f, true))
                warnH = (int)Math.Ceiling(g.MeasureString(w.Text, f, Geo.ContentW - WarnBar - 2 * WarnPad, PagePaint.Typo).Height) + 2 * WarnPad;
            return warnH;
        }

        Rectangle WarnRect() { return new Rectangle(PageGeo.Margin, BylineY + BylineHeight() + 18, Geo.ContentW, WarnHeight()); }

        void DrawWarning(Graphics g)
        {
            var r = WarnRect();
            using (var bg = new SolidBrush(Color.FromArgb(255, 244, 229)))
            using (var bar = new SolidBrush(PagePaint.VeryHigh))
            using (var ink = new SolidBrush(PagePaint.Ink))
            using (var f = PagePaint.F(11f, true))
            {
                g.FillRectangle(bg, r);
                g.FillRectangle(bar, r.Left, r.Top, WarnBar, r.Height);
                g.DrawString(Data.Warning.Text, f, ink, new RectangleF(r.Left + WarnBar + WarnPad, r.Top + WarnPad, r.Width - WarnBar - 2 * WarnPad, r.Height - WarnPad), PagePaint.Typo);
            }
        }

        /// <summary>The name shown, the period and the target: one line, or the name on its own line(s) above the rest when it
        /// is long. A name is never cut short.</summary>
        int BylineHeight()
        {
            if (bylineH >= 0) return bylineH;
            using (var bmp = PagePaint.MeasureBitmap()) using (var g = PagePaint.Measure(bmp))
            {
                bylineH = (int)Math.Ceiling(DrawByline(g, false));
            }
            return bylineH;
        }

        float DrawByline(Graphics g, bool draw)
        {
            float x = PageGeo.Margin, w = Geo.ContentW;
            string rest = PeriodText + "   \u00b7   " + TargetText;
            using (var fb = PagePaint.F(12f, true))
            using (var f = PagePaint.F(12f))
            using (var ink = new SolidBrush(PagePaint.Ink))
            using (var dim = new SolidBrush(PagePaint.Dim))
            {
                float lh = f.GetHeight(g);
                string name = (Data.Name ?? "").Trim();
                if (name == "")
                {
                    if (draw) g.DrawString(rest, f, dim, new RectangleF(x, BylineY, w, lh * 2 + 2), PagePaint.Typo);
                    return g.MeasureString(rest, f, (int)w, PagePaint.Typo).Height;
                }
                string sep = "  \u00b7  ";
                var nameSize = g.MeasureString(name, fb, (int)w, PagePaint.Typo);
                float restW = g.MeasureString(sep + rest, f, int.MaxValue, PagePaint.Typo).Width;
                bool rtl = Rtl(name);
                using (var nf = new StringFormat(PagePaint.Typo))
                {
                    if (rtl) nf.FormatFlags |= StringFormatFlags.DirectionRightToLeft;
                    if (nameSize.Height <= lh * 1.2f && nameSize.Width + restW <= w)
                    {
                        // one line: the name as its own run (a right-to-left name never pulls the dates into it), then the rest
                        if (draw)
                        {
                            g.DrawString(name, fb, ink, new RectangleF(x, BylineY, nameSize.Width + 4, lh + 2), nf);
                            g.DrawString(sep + rest, f, dim, new RectangleF(x + nameSize.Width + 4, BylineY, w - nameSize.Width - 4, lh + 2), PagePaint.Typo);
                        }
                        return lh;
                    }
                    // a long name: on its own lines (wrapped, never cut), the period and target below it
                    if (draw)
                    {
                        g.DrawString(name, fb, ink, new RectangleF(x, BylineY, w, nameSize.Height + 2), nf);
                        g.DrawString(rest, f, dim, new RectangleF(x, BylineY + nameSize.Height + 4, w, lh * 2 + 2), PagePaint.Typo);
                    }
                    return nameSize.Height + 4 + g.MeasureString(rest, f, (int)w, PagePaint.Typo).Height;
                }
            }
        }

        static bool Rtl(string s)
        {
            foreach (char c in s)
            {
                var cat = CharUnicodeInfo.GetUnicodeCategory(c);
                if (c >= 0x0590 && c <= 0x08FF || c >= 0xFB1D && c <= 0xFDFF || c >= 0xFE70 && c <= 0xFEFF) return true;
                if (char.IsLetter(c)) return false;
            }
            return false;
        }

        /// <summary>Page i as a picture (white, print colours), and its clickable areas (the website text and the QR code).
        /// The caller disposes the picture.</summary>
        public Bitmap Render(int i, out List<PdfLink> links)
        {
            lock (renderLock) return RenderPage(i, out links, i == FirstDataPage);
        }

        /// <summary>Page i, with the history warning on it when warnHere (a printout of some pages shows it on its first data
        /// page too).</summary>
        public Bitmap Render(int i, out List<PdfLink> links, bool warnHere)
        {
            lock (renderLock) return RenderPage(i, out links, warnHere);
        }

        Bitmap RenderPage(int i, out List<PdfLink> links, bool warnHere)
        {
            var p = Pages[i];
            var bmp = new Bitmap(Geo.W, Geo.H, PixelFormat.Format24bppRgb);
            bmp.SetResolution(PageGeo.Dpi, PageGeo.Dpi);
            try
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.White);
                    g.TextRenderingHint = TextRenderingHint.AntiAlias;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    DrawHeader(g, p, i);
                    if (p.Kind != "glossary") DrawByline(g, true);
                    if (p.Kind != "glossary" && warnHere && WarnHeight() > 0) DrawWarning(g);
                    int top = BodyTop(p.Kind == "glossary");
                    var body = new Rectangle(PageGeo.Margin, top, Geo.ContentW, Geo.ContentBottom - top);
                    switch (p.Kind)
                    {
                        case "stats": DrawStats(g, body); break;
                        case "compare": DrawComparePage(g, body); break;
                        case "history": DrawHistory(g, body); break;
                        case "agp": DrawAgp(g, body); break;
                        case "report":
                            if (p.Chart >= 0 && Charts[p.Chart].Body == null) DrawUnavailable(g, body, Charts[p.Chart].Reason);
                            else DrawReportBody(g, body, p.Chart >= 0 ? Charts[p.Chart].Body : ReportBody);
                            break;
                        case "table": (p.Chart >= 0 ? Charts[p.Chart].Grid : Table).Draw(g, p.Part); break;
                        case "agptable": AgpGrid.Draw(g, p.Part); break;
                        case "raw": Raw.Draw(g, p.Part); break;
                        case "glossary": Gloss.Draw(g, p.Part); break;
                    }
                    links = DrawFooter(g);
                }
                return bmp;
            }
            catch { bmp.Dispose(); throw; }
        }

        void DrawHeader(Graphics g, PageSpec p, int i)
        {
            using (var fb = PagePaint.F(11f, true))
            using (var f = PagePaint.F(10.5f))
            using (var ft = PagePaint.F(20f, true))
            using (var acc = new SolidBrush(PagePaint.Accent))
            using (var dim = new SolidBrush(PagePaint.Dim))
            using (var ink = new SolidBrush(PagePaint.Ink))
            {
                g.DrawString("GlucoWin   /   " + DocTitle, fb, acc, PageGeo.Margin, HeadY, PagePaint.Typo);
                string num = I18n.T("Page {0} of {1}", i + 1, Count);
                float nw = g.MeasureString(num, f, int.MaxValue, PagePaint.Typo).Width;
                g.DrawString(num, f, dim, Geo.W - PageGeo.Margin - nw, HeadY + 2, PagePaint.Typo);
                string title = p.Parts > 1 && p.Part > 0 ? p.Title + " " + I18n.T("(continued)") : p.Title;
                using (var sf = new StringFormat(PagePaint.Typo) { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                    g.DrawString(title, ft, ink, new RectangleF(PageGeo.Margin, TitleY, Geo.ContentW, ft.GetHeight(g) + 4), sf);
            }
        }

        /// <summary>The footer on every page: one generation time (the snapshot's), the informational note and the website at
        /// the left, a scannable QR code of the website at the right; both open the website.</summary>
        List<PdfLink> DrawFooter(Graphics g)
        {
            var links = new List<PdfLink>();
            int x = PageGeo.Margin, top = Geo.FootTop, qr = Geo.FootH;
            string note = I18n.T("Created with GlucoWin on {0}. For information only, not clinically validated: your CGM app, receiver or meter remains the reference.",
                Data.LocalNow.ToString("g", Data.Culture));
            string site = Legal.Site.TrimEnd('/');
            using (var pen = new Pen(PagePaint.Rule, 2)) g.DrawLine(pen, x, top, Geo.W - PageGeo.Margin, top);
            int textW = Geo.ContentW - qr - 40;
            using (var fn = PagePaint.F(PageGeo.NotePt))
            using (var fs = PagePaint.F(PageGeo.SitePt))
            using (var dim = new SolidBrush(PagePaint.Dim))
            using (var acc = new SolidBrush(PagePaint.Accent))
            {
                var nh = g.MeasureString(note, fn, textW, PagePaint.Typo).Height;
                var ss = g.MeasureString(site, fs, int.MaxValue, PagePaint.Typo);
                float ty = top + 16 + Math.Max(0, (qr - (nh + 8 + ss.Height)) / 2);
                g.DrawString(note, fn, dim, new RectangleF(x, ty, textW, nh + 2), PagePaint.Typo);
                var siteRect = new RectangleF(x, ty + nh + 8, ss.Width, ss.Height);
                g.DrawString(site, fs, acc, siteRect.Location, PagePaint.Typo);
                links.Add(new PdfLink(siteRect, Legal.Site));
            }
            // the QR code in whole pixels per module (sharp edges), with its 4-module light border
            var code = QrCode.Encode(Legal.Site);
            int mods = code.GetLength(0) + 8, px = PageGeo.QrPxModule, size = px * mods;
            int qx = Geo.W - PageGeo.Margin - size, qy = top + 16 + (qr - size) / 2;
            var old = g.SmoothingMode; g.SmoothingMode = SmoothingMode.None;
            g.FillRectangle(Brushes.White, qx, qy, size, size);
            for (int r = 0; r < code.GetLength(0); r++)
                for (int c = 0; c < code.GetLength(1); c++)
                    if (code[r, c]) g.FillRectangle(Brushes.Black, qx + (c + 4) * px, qy + (r + 4) * px, px, px);
            g.SmoothingMode = old;
            links.Add(new PdfLink(new RectangleF(qx, qy, size, size), Legal.Site));
            return links;
        }

        // ------------------------------------------------------------------ GLO-01: what the pages print

        /// <summary>The byline names the target with its unit ("Target 70–180 mg/dL"), or says the range is invalid.</summary>
        bool BylineTarget { get { return Data.TargetMin < Data.TargetMax; } }
        /// <summary>The statistics page shows its figures (tiles, facts, ranges, notes); otherwise only "No readings".</summary>
        bool StatsFigures { get { return Cur != null && Cur.Count > 0; } }
        /// <summary>The time in ranges bar and its labels (otherwise "Invalid target range" or "Insufficient Data").</summary>
        bool StatsBands { get { return StatsFigures && Cur.TargetsOk && Cur.Available; } }
        /// <summary>The comparison is drawn on the statistics page (not on its own page).</summary>
        bool CompareOnStats { get { return Kind == ExportKind.Visit && Options.CompareOn && !compareApart; } }
        /// <summary>The comparison has its table (otherwise it says the previous period has no readings).</summary>
        bool ComparisonRows { get { return Prev != null && Prev.Count > 0 && Comparison != null; } }
        /// <summary>A band of the time in ranges bar is labelled (a band no reading can fall in is left out).</summary>
        bool BandShown(int band) { return !Stats.BandEmpty(band, Data.TargetMin, Data.TargetMax); }

        /// <summary>GLO-01: the glossary concepts the planned pages print, page by page, from the same decisions their drawing
        /// takes: the byline, headings, metric labels, legends and captions, units and table columns. Never the generic footer,
        /// a colour, an option that prints nothing, a person's name or a date.</summary>
        internal List<ExportGlossary.Concept> UsedConcepts()
        {
            var c = new List<ExportGlossary.Concept>();
            foreach (var p in Pages)
            {
                if (p.Kind == "glossary") continue;
                c.Add(ExportGlossary.Concept.TargetRange);                  // the byline: "Target …" or "Invalid target range"
                if (BylineTarget) c.Add(ExportGlossary.Concept.Unit);        // … with the unit
                int view = p.Chart >= 0 && Charts != null ? Charts[p.Chart].View : ReportView;
                switch (p.Kind)
                {
                    case "stats": StatsConcepts(c); break;
                    case "compare": ComparisonConcepts(c); break;
                    case "history":
                        // "Glucose · unit"; the legend: target range, each point an average, gaps without readings
                        c.AddRange(new[] { ExportGlossary.Concept.Unit, ExportGlossary.Concept.TargetRange, ExportGlossary.Concept.Average, ExportGlossary.Concept.Readings });
                        break;
                    case "agp":
                        // "Daily patterns (AGP)", "Glucose · unit"; the caption: the median, the middle 50% and 90% of each half hour's readings
                        c.AddRange(new[] { ExportGlossary.Concept.Agp, ExportGlossary.Concept.Unit, ExportGlossary.Concept.Median, ExportGlossary.Concept.Percentiles, ExportGlossary.Concept.Readings });
                        break;
                    case "agptable": c.AddRange(ExportGlossary.TableConcepts(5)); break;
                    case "report":
                        c.AddRange(ExportGlossary.TitleConcepts(view));
                        if (p.Chart >= 0 && Charts[p.Chart].Body == null && Charts[p.Chart].TargetInvalid) c.Add(ExportGlossary.Concept.TargetRange);
                        break;
                    case "table": c.AddRange(ExportGlossary.TableConcepts(view)); break;
                    case "raw": c.AddRange(new[] { ExportGlossary.Concept.Readings, ExportGlossary.Concept.Unit }); break; // "Raw readings", the unit column
                }
            }
            return c;
        }

        void StatsConcepts(List<ExportGlossary.Concept> c)
        {
            if (StatsFigures)
            {
                // tiles: In range, Average (unit), GMI, Variability (CV), Coverage; facts: Standard deviation (unit), readings;
                // the heading "Time in glucose ranges"
                c.AddRange(new[] { ExportGlossary.Concept.TimeInRange, ExportGlossary.Concept.Average, ExportGlossary.Concept.Unit, ExportGlossary.Concept.Gmi,
                    ExportGlossary.Concept.Cv, ExportGlossary.Concept.Coverage, ExportGlossary.Concept.Sd, ExportGlossary.Concept.Readings });
                if (StatsBands)
                {
                    c.Add(ExportGlossary.Concept.VeryLowHigh);
                    if (BandShown(-1) || BandShown(1)) c.Add(ExportGlossary.Concept.LowHigh);
                }
                else if (!Cur.TargetsOk) c.Add(ExportGlossary.Concept.TargetRange);
                // the notes: GMI is an estimate; coverage from the spacing of stored readings; pp with the comparison
                c.AddRange(new[] { ExportGlossary.Concept.Gmi, ExportGlossary.Concept.Coverage, ExportGlossary.Concept.Readings });
                if (Kind == ExportKind.Visit && Options.CompareOn) c.Add(ExportGlossary.Concept.Pp);
            }
            if (CompareOnStats) ComparisonConcepts(c);
        }

        void ComparisonConcepts(List<ExportGlossary.Concept> c)
        {
            if (!ComparisonRows) return;
            // Average glucose (with its unit), Time in range, Below range, Above range, Data coverage; changes in pp
            c.AddRange(new[] { ExportGlossary.Concept.Average, ExportGlossary.Concept.Unit, ExportGlossary.Concept.TimeInRange, ExportGlossary.Concept.AboveBelow, ExportGlossary.Concept.Coverage });
            if (Comparison.Any(r => r.Points && r.Available)) c.Add(ExportGlossary.Concept.Pp);
        }

        // ------------------------------------------------------------------ Statistics

        /// <summary>Draws the statistics page and returns the lowest point it reached (its notes included).</summary>
        float DrawStats(Graphics g, Rectangle body)
        {
            var ci = Data.Culture;
            bool mmol = Data.Mmol;
            var st = Cur;
            float y = body.Top;
            using (var fl = PagePaint.F(11f))
            using (var fv = PagePaint.F(17f, true))
            using (var fh = PagePaint.F(13f, true))
            using (var f = PagePaint.F(11f))
            using (var fs = PagePaint.F(9.5f))
            using (var ink = new SolidBrush(PagePaint.Ink))
            using (var dim = new SolidBrush(PagePaint.Dim))
            using (var tile = new SolidBrush(PagePaint.Tile))
            {
                if (!StatsFigures)
                {
                    g.DrawString(I18n.T("No readings in this period."), f, dim, body.Left, y, PagePaint.Typo);
                    y += f.GetHeight(g) + 10;
                    if (CompareOnStats) DrawComparison(g, body, ref y, fh, f, fs, ink, dim);
                    return y;
                }
                // tiles: in range, average, GMI, variability, coverage
                var tiles = new[]
                {
                    Tuple.Create(I18n.T("In range"), ExportFigures.Pct(ExportFigures.InRange(st), ci)),
                    Tuple.Create(I18n.T("Average"), ReportCalc.Mean(st.Avg, mmol, ci) + " " + Gl.Unit(mmol)),
                    Tuple.Create("GMI", ExportFigures.Gmi(st, ci)),
                    Tuple.Create(I18n.T("Variability (CV)"), ExportFigures.Pct(st.Cv, ci)),
                    Tuple.Create(I18n.T("Coverage"), ExportFigures.Pct(ExportFigures.Coverage(st), ci))
                };
                float gap = 22, tw = (body.Width - gap * (tiles.Length - 1)) / tiles.Length, th = fl.GetHeight(g) + fv.GetHeight(g) + 34;
                for (int k = 0; k < tiles.Length; k++)
                {
                    var r = new RectangleF(body.Left + k * (tw + gap), y, tw, th);
                    using (var path = Round(r, 12)) g.FillPath(tile, path);
                    using (var sf = new StringFormat(PagePaint.Typo) { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                    {
                        g.DrawString(tiles[k].Item1, fl, dim, new RectangleF(r.X + 18, r.Y + 14, r.Width - 30, fl.GetHeight(g) + 2), sf);
                        g.DrawString(tiles[k].Item2, fv, ink, new RectangleF(r.X + 18, r.Y + 18 + fl.GetHeight(g), r.Width - 30, fv.GetHeight(g) + 2), sf);
                    }
                }
                y += th + 14;
                // the readings behind them
                string days = st.DaysTotal >= 2 ? I18n.T("Data on {0} of {1} days", st.DaysWithData, st.DaysTotal) : I18n.T("Data in {0} of {1} h", st.HoursWithData, st.HoursTotal);
                string facts = I18n.T("Standard deviation") + " " + ReportCalc.Mean(st.Sd, mmol, ci) + " " + Gl.Unit(mmol) + "   \u00b7   "
                    + I18n.T("{0} readings", st.Count.ToString("N0", ci)) + "   \u00b7   " + days;
                g.DrawString(facts, f, dim, body.Left, y, PagePaint.Typo);
                y += f.GetHeight(g) + 22;

                // time in ranges: one bar, very low on the left
                g.DrawString(I18n.T("Time in glucose ranges"), fh, ink, body.Left, y, PagePaint.Typo);
                y += fh.GetHeight(g) + 10;
                if (!StatsBands)
                {
                    g.DrawString(I18n.T(st.TargetsOk ? "Insufficient Data" : "Invalid target range"), f, dim, body.Left, y, PagePaint.Typo);
                    y += f.GetHeight(g) + 18;
                }
                else
                {
                    var s = Data.Settings;
                    var bands = new[]
                    {
                        Tuple.Create(st.VeryLow, PagePaint.VeryLow, I18n.T("Very low"), -2), Tuple.Create(st.Low, Draw.C(s.ColorAlarm), I18n.T("Low"), -1),
                        Tuple.Create(st.InRange, Draw.C(s.ColorOk), I18n.T("In range"), 0), Tuple.Create(st.High, Draw.C(s.ColorOut), I18n.T("High"), 1),
                        Tuple.Create(st.VeryHigh, PagePaint.VeryHigh, I18n.T("Very high"), 2)
                    };
                    var bar = new RectangleF(body.Left, y, body.Width, 30);
                    using (var path = Round(bar, 8))
                    {
                        var clip = g.Clip; g.SetClip(path);
                        float bx = bar.Left;
                        foreach (var b in bands)
                        {
                            float bw = (float)(b.Item1 / 100.0 * bar.Width);
                            if (bw > 0) using (var br = new SolidBrush(b.Item2)) g.FillRectangle(br, bx, bar.Top, bw + 1, bar.Height);
                            bx += bw;
                        }
                        g.Clip = clip;
                    }
                    y += bar.Height + 12;
                    var parts = bands.Where(b => BandShown(b.Item4)).Select(b => b.Item3 + " " + ExportFigures.Pct(b.Item1, ci));
                    g.DrawString(string.Join("   \u00b7   ", parts), f, ink, new RectangleF(body.Left, y, body.Width, f.GetHeight(g) * 2 + 2), PagePaint.Typo);
                    y += f.GetHeight(g) + 22;
                }
                if (CompareOnStats) DrawComparison(g, body, ref y, fh, f, fs, ink, dim);
                // notes: what the figures rest on
                var notes = new List<string>();
                if (Period != null && Period.Partial) notes.Add(I18n.T("The period ends now: today is not over yet."));
                if (Kind == ExportKind.Visit && Options.CompareOn) notes.Add(I18n.T("pp = percentage points."));
                notes.Add(I18n.T("GMI is an estimate, distinct from laboratory HbA1c."));
                notes.Add(I18n.T(MainForm.CoverageNote));
                string all = string.Join(" ", notes);
                g.DrawString(all, fs, dim, new RectangleF(body.Left, y, body.Width, Math.Max(0, body.Bottom - y)), PagePaint.Typo);
                return y + g.MeasureString(all, fs, body.Width, PagePaint.Typo).Height;
            }
        }

        /// <summary>VR-04: the comparison on its own page (when it does not fit under the summary); returns the lowest point drawn.</summary>
        float DrawComparePage(Graphics g, Rectangle body)
        {
            float y = body.Top;
            using (var fh = PagePaint.F(13f, true))
            using (var f = PagePaint.F(11f))
            using (var fs = PagePaint.F(9.5f))
            using (var ink = new SolidBrush(PagePaint.Ink))
            using (var dim = new SolidBrush(PagePaint.Dim))
                DrawComparison(g, body, ref y, fh, f, fs, ink, dim);
            return y;
        }

        void DrawComparison(Graphics g, Rectangle body, ref float y, Font fh, Font f, Font fs, Brush ink, Brush dim)
        {
            var ci = Data.Culture;
            g.DrawString(I18n.T("Previous period comparison"), fh, ink, body.Left, y, PagePaint.Typo);
            y += fh.GetHeight(g) + 8;
            if (!ComparisonRows)
            {
                g.DrawString(I18n.T("No readings in the previous period ({0}): no comparison is possible.", PrevPeriod == null ? "" : PrevPeriod.Label(ci, Data.Local)), f, dim,
                    new RectangleF(body.Left, y, body.Width, f.GetHeight(g) * 2 + 2), PagePaint.Typo);
                y += f.GetHeight(g) * 2 + 14;
                return;
            }
            float rh = f.GetHeight(g) + 12;
            float[] cx = { body.Left, body.Left + body.Width * 0.58f, body.Left + body.Width * 0.76f, body.Right };
            string prevLabel = PrevPeriod.Label(ci, Data.Local);
            using (var fb = PagePaint.F(11f, true))
            using (var pen = new Pen(PagePaint.Rule, 1.5f))
            using (var right = new StringFormat(PagePaint.Typo) { Alignment = StringAlignment.Far })
            {
                g.DrawString(I18n.T("Metric"), fb, dim, cx[0], y, PagePaint.Typo);
                g.DrawString(prevLabel, fb, dim, new RectangleF(cx[0], y, cx[1] - cx[0], rh), right);
                g.DrawString(I18n.T("Current"), fb, dim, new RectangleF(cx[1], y, cx[2] - cx[1], rh), right);
                g.DrawString(I18n.T("Change"), fb, dim, new RectangleF(cx[2], y, cx[3] - cx[2], rh), right);
                y += rh; g.DrawLine(pen, body.Left, y - 4, body.Right, y - 4);
                foreach (var row in Comparison)
                {
                    g.DrawString(row.Metric, f, dim, cx[0], y, PagePaint.Typo);
                    g.DrawString(row.Prev, f, ink, new RectangleF(cx[0], y, cx[1] - cx[0], rh), right);
                    g.DrawString(row.Cur, f, ink, new RectangleF(cx[1], y, cx[2] - cx[1], rh), right);
                    g.DrawString(row.Change, f, ink, new RectangleF(cx[2], y, cx[3] - cx[2], rh), right);
                    y += rh; g.DrawLine(pen, body.Left, y - 4, body.Right, y - 4);
                }
            }
            y += 10;
        }

        static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        // ------------------------------------------------------------------ History graph

        void DrawHistory(Graphics g, Rectangle body)
        {
            using (var fh = PagePaint.F(13f, true))
            using (var f = PagePaint.F(10f))
            using (var fs = PagePaint.F(10f))
            using (var ink = new SolidBrush(PagePaint.Ink))
            using (var dim = new SolidBrush(PagePaint.Dim))
            {
                g.DrawString(I18n.T("Glucose") + " \u00b7 " + Gl.Unit(Data.Mmol), fh, ink, body.Left, body.Top, PagePaint.Typo);
                float capH = fs.GetHeight(g) * 2 + 8;
                var rc = new RectangleF(body.Left, body.Top + fh.GetHeight(g) + 20, body.Width, body.Height - fh.GetHeight(g) - 20 - capH - 10);
                var vals = Data.Range(Period.From, Period.Last);
                if (vals.Count == 0) g.DrawString(I18n.T("No data in this period"), f, dim, rc.Left, rc.Top + rc.Height / 2, PagePaint.Typo);
                else Draw.Chart(g, rc, vals, Period.From, Period.To, Data.Settings, true, f, PagePaint.Rule, PagePaint.Dim);
                g.DrawString(I18n.T("Shaded band: your target range. A gap in the line: no readings. Over long periods each point is an average, and the light line shows the lowest and highest reading."),
                    fs, dim, new RectangleF(body.Left, body.Bottom - capH, body.Width, capH), PagePaint.Typo);
            }
        }

        // ------------------------------------------------------------------ Daily patterns (AGP)

        void DrawAgp(Graphics g, Rectangle body)
        {
            using (var fh = PagePaint.F(13f, true))
            using (var f = PagePaint.F(10f))
            using (var dim = new SolidBrush(PagePaint.Dim))
            using (var ink = new SolidBrush(PagePaint.Ink))
            {
                g.DrawString(I18n.T("Glucose") + " \u00b7 " + Gl.Unit(Data.Mmol), fh, ink, body.Left, body.Top, PagePaint.Typo);
                float capH = f.GetHeight(g) * 3 + 8;
                var rc = new RectangleF(body.Left, body.Top + fh.GetHeight(g) + 20, body.Width, body.Height - fh.GetHeight(g) - 20 - capH - 10);
                DrawAgpChart(g, rc, Agp, Data.Settings, f, PagePaint.Dim, PagePaint.Rule, PagePaint.Accent);
                g.DrawString(I18n.T("The line is the median; the bands hold the middle 50% and 90% of each half hour's readings. Half hours without enough data are left empty.") + " " + I18n.T(MainForm.AgpDaysNote), f, dim, new RectangleF(body.Left, body.Bottom - capH, body.Width, capH), PagePaint.Typo);
            }
        }

        /// <summary>The glucose profile as the Reports card draws it (Calc.Agp): target band, 5–95 % and 25–75 % bands over each
        /// run of half hours with enough readings, the median line, hour labels. Half hours without enough data stay empty.</summary>
        internal static void DrawAgpChart(Graphics g, RectangleF rc, Calc.AgpResult res, AppSettings s, Font f, Color dim, Color border, Color acc)
        {
            const int B = Calc.AgpResult.Bins;
            var agp = res.P;
            bool any = Enumerable.Range(0, B).Any(b => !double.IsNaN(agp[b, 2]));
            using (var db = new SolidBrush(dim))
            {
                if (!any) { g.DrawString(I18n.T(res.Any ? "Insufficient Data" : "No data in this period"), f, db, rc.Left, rc.Top + rc.Height / 2, PagePaint.Typo); return; }
                string lo = Gl.Fmt(s.TargetMin, s.UseMmol), hi = Gl.Fmt(s.TargetMax, s.UseMmol);
                float fh = f.GetHeight(g), lab = Math.Max(g.MeasureString(lo, f, int.MaxValue, PagePaint.Typo).Width, g.MeasureString(hi, f, int.MaxValue, PagePaint.Typo).Width) + 12;
                var plot = new RectangleF(rc.X + lab, rc.Y + fh / 2 + 4, rc.Width - lab, rc.Height - fh - fh / 2 - 14);
                double min = 40, max = 250;
                for (int b = 0; b < B; b++) if (!double.IsNaN(agp[b, 4])) max = Math.Max(max, agp[b, 4] + 20);
                Func<double, float> Y = v => plot.Bottom - (float)((Math.Max(min, Math.Min(max, v)) - min) / (max - min)) * plot.Height;
                Func<int, float> X = b => plot.X + (b + 0.5f) * plot.Width / B;
                using (var br = new SolidBrush(Color.FromArgb(40, Draw.C(s.ColorOk))))
                    g.FillRectangle(br, plot.X, Y(s.TargetMax), plot.Width, Y(s.TargetMin) - Y(s.TargetMax));
                using (var pen = new Pen(border, 1.5f)) g.DrawLine(pen, plot.X, plot.Bottom, plot.Right, plot.Bottom);
                g.DrawString(hi, f, db, rc.X, Y(s.TargetMax) - fh / 2, PagePaint.Typo);
                g.DrawString(lo, f, db, rc.X, Y(s.TargetMin) - fh / 2, PagePaint.Typo);
                for (int h = 0; h <= 24; h += 3)
                {
                    string t = (h % 24).ToString("00") + ":00";
                    float tw = g.MeasureString(t, f, int.MaxValue, PagePaint.Typo).Width;
                    g.DrawString(t, f, db, Math.Min(plot.Right - tw, Math.Max(plot.X, plot.X + h * plot.Width / 24 - tw / 2)), plot.Bottom + 6, PagePaint.Typo);
                }
                foreach (var band in new[] { Tuple.Create(0, 4, 50), Tuple.Create(1, 3, 120) })
                    using (var br = new SolidBrush(Color.FromArgb(band.Item3, acc)))
                        for (int b = 0; b < B; )
                        {
                            if (double.IsNaN(agp[b, 0])) { b++; continue; }
                            int e = b;
                            while (e + 1 < B && !double.IsNaN(agp[e + 1, 0])) e++;
                            if (e > b)
                            {
                                var pts = new List<PointF>();
                                for (int k = b; k <= e; k++) pts.Add(new PointF(X(k), Y(agp[k, band.Item2])));
                                for (int k = e; k >= b; k--) pts.Add(new PointF(X(k), Y(agp[k, band.Item1])));
                                g.FillPolygon(br, pts.ToArray());
                            }
                            b = e + 1;
                        }
                using (var pen = new Pen(acc, 3.5f) { LineJoin = LineJoin.Round })
                    for (int b = 0; b + 1 < B; b++)
                        if (!double.IsNaN(agp[b, 2]) && !double.IsNaN(agp[b + 1, 2]))
                            g.DrawLine(pen, X(b), Y(agp[b, 2]), X(b + 1), Y(agp[b + 1, 2]));
            }
        }

        // ------------------------------------------------------------------ Reports card graph

        /// <summary>VC-04: a ticked chart that cannot be drawn for this period: its page says why, in the middle of the body.</summary>
        void DrawUnavailable(Graphics g, Rectangle body, string reason)
        {
            using (var f = PagePaint.F(13f))
            using (var dim = new SolidBrush(PagePaint.Dim))
            using (var sf = new StringFormat(PagePaint.Typo) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(reason ?? I18n.T("There is not enough data for this chart in this period."), f, dim, new RectangleF(body.Left, body.Top, body.Width, body.Height * 0.6f), sf);
        }

        void DrawReportBody(Graphics g, Rectangle body, Bitmap pic)
        {
            if (pic == null) return;
            float s = Math.Min((float)body.Width / pic.Width, (float)body.Height / pic.Height);
            float w = pic.Width * s, h = pic.Height * s;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(pic, new RectangleF(body.Left + (body.Width - w) / 2, body.Top, w, h));
        }

        // ------------------------------------------------------------------ output

        /// <summary>The PDF of every page, one page picture in memory at a time. A cancelled token stops it before anything is
        /// returned (nothing is written by this method). progress(i) is told before page i is drawn.</summary>
        public byte[] Pdf(CancellationToken cancel, Action<int> progress)
        {
            if (Error != null || Count == 0) return null;
            List<PdfLink> last = null;
            return ReportPdf.Build(Count, i =>
            {
                cancel.ThrowIfCancellationRequested();
                if (progress != null) progress(i);
                return Render(i, out last);
            }, b => b.Dispose(), Geo.Letter, 0, i => last);
        }

        /// <summary>A safe, descriptive file name: GlucoWin, the person's name only when it is printed on the report, what it is
        /// and its dates.</summary>
        public string FileName()
        {
            string what = Kind == ExportKind.Visit ? "visit-report" : Kind == ExportKind.History ? "history" : Kind == ExportKind.Statistics ? "statistics"
                : ReportTag ?? "report";
            var inv = CultureInfo.InvariantCulture;
            string dates = Period == null ? "" : Period.StartDate == Period.EndDate ? Period.EndDate.ToString("yyyy-MM-dd", inv)
                : Period.StartDate.ToString("yyyy-MM-dd", inv) + "_" + Period.EndDate.ToString("yyyy-MM-dd", inv);
            return "GlucoWin" + ShortTag(MainForm.FileTag(Data.Name)) + "-" + what + (dates == "" ? "" : "-" + dates) + ".pdf";
        }

        /// <summary>VR-04: at most this many characters of the name go into a suggested file name (the report itself shows
        /// the whole name), so a long name never makes a file name Windows cannot use.</summary>
        public const int MaxFileNameChars = 40;

        static string ShortTag(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return "";
            var si = new StringInfo(tag.Substring(1));
            return si.LengthInTextElements <= MaxFileNameChars ? tag : "-" + si.SubstringByTextElements(0, MaxFileNameChars).Trim();
        }

        /// <summary>VR-02/04: the print job's title in the Windows print queue: what it is and its dates, never a name (queues
        /// can be seen by others), always short.</summary>
        public string JobName()
        {
            string f = FileName();
            string tag = ShortTag(MainForm.FileTag(Data.Name));
            if (tag != "") f = "GlucoWin" + f.Substring(("GlucoWin" + tag).Length);
            return f.EndsWith(".pdf", StringComparison.Ordinal) ? f.Substring(0, f.Length - 4) : f;
        }
        public string ReportTag;

        public void Dispose()
        {
            if (ReportBody != null) { ReportBody.Dispose(); ReportBody = null; }
            if (Charts != null) { foreach (var c in Charts) if (c.Body != null) c.Body.Dispose(); Charts = null; }
        }
    }

    // ====================================================================== compact raw readings

    /// <summary>Every recorded reading of the period, in order, in narrow side-by-side blocks (Time | value), flowing down each
    /// block and then across, as Readings by day does: small readable type, light banding, the headings repeated on every
    /// block, the date at every day boundary and at the top of a block that continues a day. A repeated local hour (clock
    /// change) carries its UTC offset. Nothing is sampled, skipped or invented. Lines are worked out once (positions only);
    /// pages are drawn one at a time.</summary>
    sealed class RawLayout
    {
        public struct Line { public int Reading; public DateTime Date; public bool Cont; }
        readonly List<GlucoseValue> rows;
        readonly ExportData data;
        readonly PageGeo geo;
        readonly int top;
        public readonly List<List<List<Line>>> PagesL = new List<List<List<Line>>>();
        public int Blocks { get; private set; }
        public int LinesPerBlock { get; private set; }
        int timeW, valW, rowH, blockW, infoH;
        const int Gap = 20, Pad = 10;
        public const float FontPt = 8.5f; // as the Readings by day PDF table

        public int Count { get { return PagesL.Count; } }
        public int Readings { get { return rows.Count; } }

        public RawLayout(List<GlucoseValue> rows, ExportData data, PageGeo geo, int top)
        {
            this.rows = rows; this.data = data; this.geo = geo; this.top = top;
            using (var bmp = PagePaint.MeasureBitmap()) using (var g = PagePaint.Measure(bmp))
            using (var f = PagePaint.F(FontPt)) using (var fb = PagePaint.F(FontPt, true))
            {
                rowH = (int)Math.Ceiling(f.GetHeight(g) * 1.16);
                infoH = (int)Math.Ceiling(f.GetHeight(g)) + 12;
                float tw = g.MeasureString(I18n.Tc("clock", "Time"), fb, int.MaxValue, PagePaint.Typo).Width;
                tw = Math.Max(tw, g.MeasureString(TimeText(new DateTime(2000, 1, 1, 22, 59, 0), false, TimeSpan.Zero), f, int.MaxValue, PagePaint.Typo).Width);
                if (rows.Any(r => Ambiguous(r.Time))) tw = Math.Max(tw, g.MeasureString(TimeText(new DateTime(2000, 1, 1, 22, 59, 0), true, TimeSpan.FromHours(-10)), f, int.MaxValue, PagePaint.Typo).Width);
                float dw = g.MeasureString(DateText(new DateTime(2000, 12, 28), true), fb, int.MaxValue, PagePaint.Typo).Width;
                float vw = Math.Max(g.MeasureString(Gl.Unit(data.Mmol), fb, int.MaxValue, PagePaint.Typo).Width, g.MeasureString(data.Mmol ? "33.3" : "888", fb, int.MaxValue, PagePaint.Typo).Width);
                timeW = (int)Math.Ceiling(tw) + 2 * Pad; valW = (int)Math.Ceiling(vw) + 2 * Pad + 8;
                blockW = Math.Max(timeW + valW, (int)Math.Ceiling(dw) + 2 * Pad);
            }
            Blocks = Math.Max(1, (geo.ContentW + Gap) / (blockW + Gap));
            // VR-04: the lines that really fit under the page header. Too few is "does not fit": nothing is laid out (the
            // revision is blocked), never rows forced into no room.
            int fit = (geo.ContentBottom - top - infoH - rowH) / rowH;
            Fits = fit >= MinLines;
            LinesPerBlock = Math.Max(0, fit);
            if (Fits) Flow();
        }

        /// <summary>Fewest lines a block must hold (a date line and readings) for the raw readings to be usable.</summary>
        public const int MinLines = 6;
        /// <summary>At least MinLines lines fit under the page header (otherwise no page is laid out).</summary>
        public bool Fits { get; private set; }
        /// <summary>The room the table needs under the page header: its information line, the heading row and MinLines lines.</summary>
        public int Need { get { return infoH + rowH * (1 + MinLines); } }

        bool Ambiguous(long t) { return data.Zone.IsAmbiguousTime(data.Local(t)); }

        static string TimeText(DateTime local, bool ambiguous, TimeSpan offset)
        {
            string t = Gl.Use24 ? local.ToString("HH:mm", CultureInfo.InvariantCulture) : Gl.T(local, false);
            if (!ambiguous) return t;
            string sign = offset < TimeSpan.Zero ? "\u2212" : "+";
            var a = offset.Duration();
            return t + " UTC" + sign + a.Hours.ToString(CultureInfo.InvariantCulture) + (a.Minutes != 0 ? ":" + a.Minutes.ToString("00") : "");
        }

        string DateText(DateTime d, bool cont) { return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + (cont ? " " + I18n.T("(cont.)") : ""); }

        /// <summary>Fills blocks down then across; a day's date line never ends a block on its own.</summary>
        void Flow()
        {
            List<List<Line>> page = null;
            List<Line> block = null;
            DateTime prev = DateTime.MinValue;
            Action close = () =>
            {
                if (block == null || block.Count == 0) return;
                if (page == null || page.Count == Blocks) { page = new List<List<Line>>(); PagesL.Add(page); }
                page.Add(block);
                block = null;
            };
            for (int i = 0; i < rows.Count; i++)
            {
                var d = data.Local(rows[i].Time).Date;
                if (block != null && d != prev && block.Count + 2 > LinesPerBlock) close();
                if (block == null) block = new List<Line>();
                if (d != prev) block.Add(new Line { Reading = -1, Date = d });
                else if (block.Count == 0) block.Add(new Line { Reading = -1, Date = d, Cont = true });
                prev = d;
                block.Add(new Line { Reading = i, Date = d });
                if (block.Count >= LinesPerBlock) close();
            }
            close();
        }

        /// <summary>The readings on page p, in order (for checks).</summary>
        public IEnumerable<int> ReadingsOn(int p)
        {
            foreach (var b in PagesL[p]) foreach (var l in b) if (l.Reading >= 0) yield return l.Reading;
        }

        public void Draw(Graphics g, int p)
        {
            int x0 = PageGeo.Margin;
            using (var f = PagePaint.F(FontPt)) using (var fb = PagePaint.F(FontPt, true))
            using (var ink = new SolidBrush(PagePaint.Ink)) using (var dim = new SolidBrush(PagePaint.Dim))
            using (var head = new SolidBrush(PagePaint.Head)) using (var stripe = new SolidBrush(PagePaint.Stripe))
            using (var right = new StringFormat(PagePaint.Typo) { Alignment = StringAlignment.Far })
            {
                var oldHint = g.TextRenderingHint; g.TextRenderingHint = TextRenderingHint.AntiAlias;
                var oldSm = g.SmoothingMode; g.SmoothingMode = SmoothingMode.None;
                if (rows.Count == 0 || p >= PagesL.Count)
                {
                    g.DrawString(I18n.T("No readings in this period."), f, dim, x0, top, PagePaint.Typo);
                    return;
                }
                var on = ReadingsOn(p).ToList();
                string info = I18n.T("Local time") + "   \u00b7   " + Gl.Unit(data.Mmol);
                string count = I18n.T("Readings {0}–{1} of {2}", (on[0] + 1).ToString("N0", data.Culture), (on[on.Count - 1] + 1).ToString("N0", data.Culture), rows.Count.ToString("N0", data.Culture));
                g.DrawString(info, fb, ink, x0, top, PagePaint.Typo);
                g.DrawString(count, f, dim, new RectangleF(x0, top, geo.ContentW, infoH), right);
                int y0 = top + infoH;
                var blocks = PagesL[p];
                for (int b = 0; b < blocks.Count; b++)
                {
                    int x = x0 + b * (blockW + Gap);
                    g.FillRectangle(head, x, y0, blockW, rowH);
                    g.DrawString(I18n.Tc("clock", "Time"), fb, ink, x + Pad, y0 + 3, PagePaint.Typo);
                    g.DrawString(Gl.Unit(data.Mmol), fb, ink, new RectangleF(x, y0 + 3, blockW - Pad, rowH), right);
                    int band = 0;
                    for (int k = 0; k < blocks[b].Count; k++)
                    {
                        var l = blocks[b][k];
                        int y = y0 + rowH * (k + 1);
                        if (l.Reading < 0)
                        {
                            g.DrawString(DateText(l.Date, l.Cont), fb, ink, x + Pad, y + 3, PagePaint.Typo);
                            band = 0;
                            continue;
                        }
                        if (band++ % 2 == 1) g.FillRectangle(stripe, x, y, blockW, rowH);
                        var r = rows[l.Reading];
                        var local = data.Local(r.Time);
                        bool amb = data.Zone.IsAmbiguousTime(local);
                        g.DrawString(TimeText(local, amb, data.Zone.GetUtcOffset(DateTimeOffset.FromUnixTimeMilliseconds(r.Time).UtcDateTime)), f, ink, x + Pad, y + 3, PagePaint.Typo);
                        g.DrawString(data.Mmol ? (r.Mgdl / Gl.Factor).ToString("0.0", data.Culture) : r.Mgdl.ToString(CultureInfo.InvariantCulture), fb, ink, new RectangleF(x, y + 3, blockW - Pad, rowH), right);
                    }
                }
                g.TextRenderingHint = oldHint; g.SmoothingMode = oldSm;
            }
        }
    }

    // ====================================================================== a report's derived table

    /// <summary>A report's own table (the CSV's rows, e.g. GMI by day) in side-by-side blocks inside the page template, the
    /// headings on every block, light banding; too-wide columns narrow in proportion (long text ends in "…").</summary>
    sealed class GridLayout
    {
        readonly List<string[]> table;
        readonly PageGeo geo;
        readonly int top, rowH, tableW, rowsPerBlock;
        readonly int[] colW;
        const int Gap = 30, Pad = 10;
        public int Blocks { get; private set; }
        public int Count { get; private set; }
        public int RowsPerPage { get { return rowsPerBlock * Blocks; } }

        /// <summary>VC-09: the two tables of 24 hourly rows (Average by hour, In range by hour) whose padding may be trimmed
        /// so the last hour does not spill onto a page of its own.</summary>
        public static bool HourlyView(int view) { return view == 4 || view == 7; }
        /// <summary>The smallest row allowed when trimming: the taller of the regular and bold text plus 2 px above and below.</summary>
        public int MinRowH { get; private set; }
        /// <summary>The row height of an untrimmed table (also the height in use when nothing was trimmed).</summary>
        public int NormalRowH { get; private set; }
        public int RowH { get { return rowH; } }
        public int Top { get { return top; } }
        /// <summary>True when the padding was trimmed so all 24 hours share one page (VC-09), or a full Visit AGP table
        /// shares two (AGP-02).</summary>
        public bool Compact { get; private set; }

        public GridLayout(List<string[]> table, PageGeo geo, int top) : this(table, geo, top, -1) { }

        /// <param name="view">The Reports card view the table belongs to (-1 none); only views 4 and 7 may be made compact.</param>
        public GridLayout(List<string[]> table, PageGeo geo, int top, int view) : this(table, geo, top, view, false) { }

        /// <param name="visitAgp">AGP-02: the Doctor Visit Report's AGP table: a full one (48 half hours) goes on two pages,
        /// 00:00 to 11:30 and 12:00 to 23:30, when that is readable (see the constructor).</param>
        public GridLayout(List<string[]> table, PageGeo geo, int top, int view, bool visitAgp)
        {
            this.table = table; this.geo = geo; this.top = top;
            int cols = table[0].Length;
            colW = new int[cols];
            int textH;
            using (var bmp = PagePaint.MeasureBitmap()) using (var g = PagePaint.Measure(bmp))
            using (var f = PagePaint.F(9f)) using (var fb = PagePaint.F(9f, true))
            {
                for (int r = 0; r < Math.Min(table.Count, 3000); r++)
                    for (int c = 0; c < cols && c < table[r].Length; c++)
                        colW[c] = Math.Max(colW[c], (int)Math.Ceiling(g.MeasureString(table[r][c] ?? "", r == 0 ? fb : f, int.MaxValue, PagePaint.Typo).Width) + 2 * Pad);
                rowH = (int)Math.Ceiling(f.GetHeight(g) * 1.3);
                textH = (int)Math.Ceiling(Math.Max(f.GetHeight(g), fb.GetHeight(g)));
            }
            NormalRowH = rowH;
            MinRowH = textH + 4;
            int usable = geo.ContentW, sum = colW.Sum();
            if (sum > usable) { for (int c = 0; c < cols; c++) colW[c] = Math.Max(30, colW[c] * usable / sum); sum = colW.Sum(); }
            tableW = sum;
            Blocks = Math.Max(1, (usable + Gap) / (tableW + Gap));
            // VR-04: the rows that really fit under the page header; too few is "does not fit" (never forced into no room)
            int fit = (geo.ContentBottom - top - rowH) / rowH;
            // VC-09: a full table of 24 hours that would leave its last rows for another page gets just enough less padding
            // to keep every hour on one page (the heading row and the bottom border included, never below MinRowH);
            // when even that does not fit, normal pagination stays
            int dataRows = table.Count - 1;
            if (HourlyView(view) && dataRows == 24 && fit * Blocks < dataRows)
            {
                int perBlock = (dataRows + Blocks - 1) / Blocks;
                int h = (geo.ContentBottom - top - 1) / (perBlock + 1); // + 1: the border is drawn on the last row's lower edge
                if (h >= MinRowH && h < rowH) { rowH = h; fit = perBlock; Compact = true; }
            }
            // AGP-02: the Visit report's full AGP table (48 half hours) that needs more than one page goes on two, 24 rows each:
            // with its normal spacing when 24 rows fit, otherwise with just enough less padding (as VC-09, never below
            // MinRowH); when even that does not fit, normal pagination stays. One page, when it fits, stays one page.
            else if (visitAgp && dataRows == 48 && fit * Blocks < dataRows)
            {
                int perBlock = (24 + Blocks - 1) / Blocks;
                if (fit >= perBlock) fit = perBlock;
                else
                {
                    int h = (geo.ContentBottom - top - 1) / (perBlock + 1); // + 1: the border is drawn on the last row's lower edge
                    if (h >= MinRowH && h < rowH) { rowH = h; fit = perBlock; Compact = true; }
                }
            }
            Fits = fit >= MinRows;
            rowsPerBlock = Math.Max(1, fit);
            int data = table.Count - 1;
            Count = !Fits || data <= 0 ? 0 : (data + RowsPerPage - 1) / RowsPerPage;
        }

        /// <summary>Fewest table rows a page block must hold (under its heading row) for the table to be usable.</summary>
        public const int MinRows = 3;
        /// <summary>At least MinRows rows fit under the page header.</summary>
        public bool Fits { get; private set; }
        /// <summary>The room the table needs under the page header: the heading row and MinRows rows.</summary>
        public int Need { get { return rowH * (1 + MinRows); } }

        public void Draw(Graphics g, int p)
        {
            using (var f = PagePaint.F(9f)) using (var fb = PagePaint.F(9f, true))
            using (var ink = new SolidBrush(PagePaint.Ink)) using (var head = new SolidBrush(PagePaint.Head)) using (var stripe = new SolidBrush(PagePaint.Stripe))
            using (var line = new Pen(PagePaint.Rule))
            using (var sf = new StringFormat(PagePaint.Typo) { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.LineLimit })
            {
                int first = 1 + p * RowsPerPage, last = Math.Min(table.Count - 1, (p + 1) * RowsPerPage);
                for (int b = 0; b < Blocks; b++)
                {
                    int r0 = first + b * rowsPerBlock;
                    if (r0 > last) break;
                    int n = Math.Min(rowsPerBlock, last - r0 + 1), x0 = PageGeo.Margin + b * (tableW + Gap);
                    g.FillRectangle(head, x0, top, tableW, rowH);
                    Cells(g, table[0], x0, top, fb, ink, sf);
                    for (int k = 0; k < n; k++)
                    {
                        int y = top + rowH * (k + 1);
                        if (k % 2 == 1) g.FillRectangle(stripe, x0, y, tableW, rowH);
                        Cells(g, table[r0 + k], x0, y, f, ink, sf);
                    }
                    g.DrawRectangle(line, x0, top, tableW, rowH * (n + 1));
                }
            }
        }

        void Cells(Graphics g, string[] row, int x, int y, Font f, Brush b, StringFormat sf)
        {
            for (int c = 0; c < colW.Length; c++)
            {
                g.DrawString(c < row.Length ? row[c] ?? "" : "", f, b, new RectangleF(x + Pad, y + (rowH - f.GetHeight(g)) / 2, colW[c] - 2 * Pad, rowH), sf);
                x += colW[c];
            }
        }
    }

    // ====================================================================== glossary

    /// <summary>The glossary in two columns, flowing down the first column, then the second, then on to the next page.</summary>
    sealed class GlossaryLayout
    {
        readonly List<ExportGlossary.Term> terms;
        readonly PageGeo geo;
        readonly int top, colW;
        readonly List<List<Tuple<int, int, float>>> pages = new List<List<Tuple<int, int, float>>>(); // term, column, y
        const int Gap = 50;
        public int Count { get { return pages.Count; } }
        public IEnumerable<ExportGlossary.Term> Terms { get { return terms; } }

        public GlossaryLayout(List<ExportGlossary.Term> terms, PageGeo geo, int top)
        {
            this.terms = terms; this.geo = geo; this.top = top;
            colW = (geo.ContentW - Gap) / 2;
            using (var bmp = PagePaint.MeasureBitmap()) using (var g = PagePaint.Measure(bmp))
            using (var fn = PagePaint.F(11f, true)) using (var ft = PagePaint.F(10.5f))
            {
                List<Tuple<int, int, float>> page = null;
                int col = 0; float y = top;
                for (int i = 0; i < terms.Count; i++)
                {
                    float h = 14 + fn.GetHeight(g) + 4 + g.MeasureString(terms[i].Text, ft, colW, PagePaint.Typo).Height + 10;
                    if (page == null) { page = new List<Tuple<int, int, float>>(); pages.Add(page); col = 0; y = top; }
                    if (y + h > geo.ContentBottom && y > top)
                    {
                        if (col == 0) { col = 1; y = top; }
                        else { page = new List<Tuple<int, int, float>>(); pages.Add(page); col = 0; y = top; }
                    }
                    page.Add(Tuple.Create(i, col, y));
                    y += h;
                }
                // GLO-01: no term used, no glossary page
            }
        }

        public void Draw(Graphics g, int p)
        {
            using (var fn = PagePaint.F(11f, true)) using (var ft = PagePaint.F(10.5f))
            using (var acc = new SolidBrush(PagePaint.Accent)) using (var ink = new SolidBrush(PagePaint.Ink))
            using (var pen = new Pen(PagePaint.Rule, 1.5f))
                foreach (var e in pages[p])
                {
                    float x = PageGeo.Margin + e.Item2 * (colW + Gap), y = e.Item3;
                    g.DrawLine(pen, x, y, x + colW, y);
                    g.DrawString(terms[e.Item1].Name, fn, acc, x, y + 10, PagePaint.Typo);
                    g.DrawString(terms[e.Item1].Text, ft, ink, new RectangleF(x, y + 14 + fn.GetHeight(g), colW, 400), PagePaint.Typo);
                }
        }
    }
}
