using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace LockOn5 {
  // ODS operations independent of the legacy GSM/VAPE engine. Never modifies the input files.
  internal sealed class TfSale {
    public string Phone, Payment, Source, Employee; public DateTime Day; public decimal Price; public decimal? Cost;
    public string Imei { get { return Regex.Match(Phone, @"(?<!\d)\d{15}(?!\d)").Value; } }
    public decimal Commission { get { if (!Cost.HasValue || Cost.Value < 0 || Cost.Value > Price) throw new InvalidDataException("Sprawdź cenę zakupu telefonu: " + Phone); return TfCalc.Round((Price-Cost.Value)*.10m); } }
  }
  internal sealed class TfReport {
    public string Employee, Source; public DateTime Day; public decimal Gross; public readonly List<TfSale> Sales = new List<TfSale>();
    public decimal Adjusted { get { var n=Gross-Sales.Sum(s=>s.Price); if(n<0) throw new InvalidDataException("Sprzedaż telefonów przekracza utarg: "+Source); return n; } }
  }
  internal sealed class TfPerson { public string Name; public int Who, Turnover, Bonus, Payout; }
  internal sealed class TfPayroll {
    public string Path; public XDocument Doc; public XElement Table; public readonly List<TfPerson> People=new List<TfPerson>(); public readonly Dictionary<DateTime,int> Days=new Dictionary<DateTime,int>();
  }
  internal static class TfCalc {
    static readonly XNamespace T="urn:oasis:names:tc:opendocument:xmlns:table:1.0", O="urn:oasis:names:tc:opendocument:xmlns:office:1.0", X="urn:oasis:names:tc:opendocument:xmlns:text:1.0";
    static readonly XNamespace CE="urn:org:documentfoundation:names:experimental:calc:xmlns:calcext:1.0";
    // Accept supplier spelling variants, including markers adjacent to an IMEI.
    static readonly Regex Mark=new Regex(@"(?<!\p{L})tele[\s\p{Pd}_]*fa[ck]tor(?:y)?(?!\p{L})",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static readonly Regex DateMark=new Regex(@"(?<!\d)(\d{1,2})[.\-_](\d{1,2})[.\-_](\d{4})(?!\d)");
    static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
    public static decimal Round(decimal x) { return Math.Round(x,2,MidpointRounding.AwayFromZero); }
    public static decimal Money(string s) {
      decimal n; if (!decimal.TryParse((s??"").Replace(" ","").Replace("\u00a0","").Replace(',','.'),NumberStyles.AllowDecimalPoint|NumberStyles.AllowLeadingSign,Inv,out n) || n<0 || n!=Round(n)) throw new InvalidDataException("Wpisz prawidłową nieujemną kwotę (maks. 2 miejsca po przecinku)."); return n;
    }
    static DateTime Date(string s) { var m=DateMark.Match(s??""); if(!m.Success) throw new InvalidDataException("Brak daty DD.MM.RRRR: "+s); return new DateTime(int.Parse(m.Groups[3].Value),int.Parse(m.Groups[2].Value),int.Parse(m.Groups[1].Value)); }
    public static XDocument Read(string path) {
      using(var z=ZipFile.OpenRead(path)) { var e=z.GetEntry("content.xml"); if(e==null||e.Length>32*1024*1024) throw new InvalidDataException("Nieprawidłowy lub zbyt duży plik ODS."); using(var input=e.Open()) using(var reader=XmlReader.Create(input,new XmlReaderSettings { DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=32*1024*1024 })) return XDocument.Load(reader,LoadOptions.PreserveWhitespace); }
    }
    static List<XElement> Sheets(XDocument d) { var x=d.Descendants(O+"spreadsheet").FirstOrDefault(); if(x==null) throw new InvalidDataException("Brak arkuszy ODS."); return x.Elements(T+"table").ToList(); }
    static int Repeated(XElement e,string attr) { int n; return int.TryParse((string)e.Attribute(T+attr),out n)&&n>0?n:1; }
    static Dictionary<int,XElement> Expand(IEnumerable<XElement> elements,string attr,int max) {
      var result=new Dictionary<int,XElement>(); long pos=1; foreach(var e in elements) { int n=Repeated(e,attr); for(long i=pos;i<pos+n&&i<=max;i++) result[(int)i]=e; pos+=n; if(pos>max) break; } return result;
    }
    static Dictionary<int,XElement> Rows(XElement t,int limit=10000) { return Expand(t.Elements(T+"table-row"),"number-rows-repeated",limit); }
    static IEnumerable<XElement> CellNodes(XElement r) { return r.Elements().Where(e=>e.Name==T+"table-cell"||e.Name==T+"covered-table-cell"); }
    static Dictionary<int,XElement> Cells(XElement r) { return Expand(CellNodes(r),"number-columns-repeated",24); }
    static XElement At(Dictionary<int,XElement> d,int i) { XElement e; return d.TryGetValue(i,out e)?e:null; }
    // ODS represents some whitespace as elements rather than text nodes.
    static string ParagraphText(XElement e) {
      return string.Concat(e.Nodes().Select(n=>{
        var t=n as XText; if(t!=null)return t.Value;
        var x=n as XElement; if(x==null)return "";
        if(x.Name==X+"s"||x.Name==X+"tab"||x.Name==X+"line-break")return " ";
        return ParagraphText(x);
      }));
    }
    static string Text(XElement c) { return c==null?"":string.Join(" ",c.Elements(X+"p").Select(ParagraphText)).Trim(); }
    static bool IsMarked(string text) { return Mark.IsMatch(Regex.Replace(text,@"\p{Cf}","")); }
    static decimal? Num(XElement c) { if(c==null)return null; var v=(string)c.Attribute(O+"value"); decimal n; if(v!=null) { if(!decimal.TryParse(v,NumberStyles.Float,Inv,out n)) throw new InvalidDataException("Nieprawidłowa liczba w ODS."); return n; } var s=Text(c); return s==""?(decimal?)null:Money(s); }
    static decimal Value(XElement c) { return Num(c)??0m; }
    static string Formula(XElement c) { return (string)c.Attribute(T+"formula")??""; }
    public static TfPayroll Payroll(string path) {
      var d=Read(path); var t=Sheets(d).First(); var p=new TfPayroll {Path=Path.GetFullPath(path),Doc=d,Table=t}; var rr=Rows(t,72); var h=Cells(rr[2]);
      p.People.Add(new TfPerson{Name=Text(At(h,3)),Who=3,Turnover=7,Bonus=9,Payout=2}); p.People.Add(new TfPerson{Name=Text(At(h,4)),Who=4,Turnover=11,Bonus=13,Payout=4});
      if(p.People.Any(x=>x.Name==""||!Text(At(h,x.Turnover)).StartsWith("UTARG",StringComparison.OrdinalIgnoreCase))||p.People[0].Name.Equals(p.People[1].Name,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Nieobsługiwany układ wypłat (oczekiwano kolumn G i K).");
      for(int i=3;i<=34;i++) { var date=Text(At(Cells(rr[i]),1)); if(date!="")p.Days.Add(Date(date),i); }
      if(!Text(At(Cells(rr[35]),1)).Equals("Suma",StringComparison.OrdinalIgnoreCase)||!Text(At(Cells(rr[38]),1)).StartsWith("wypłaty",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Nieobsługiwany układ sum i wypłat.");
      return p;
    }
    public static TfReport Scan(string path,IEnumerable<TfPerson> people) {
      string file=Path.GetFileName(path); var name=people.Where(p=>Regex.IsMatch(file,@"(?<!\w)"+Regex.Escape(p.Name)+@"(?!\w)",RegexOptions.IgnoreCase)).ToList(); if(name.Count!=1)throw new InvalidDataException("Nazwa zestawienia musi zawierać dokładnie jedno imię z pliku wypłat: "+file);
      var r=new TfReport{Employee=name[0].Name,Day=Date(file),Source=file}; var rows=Rows(Sheets(Read(path)).First()); var h=Cells(rows[1]);
      if(Text(At(h,1)).IndexOf("gotówk",StringComparison.OrdinalIgnoreCase)<0||Text(At(h,8)).IndexOf("karta",StringComparison.OrdinalIgnoreCase)<0)throw new InvalidDataException("Nieobsługiwany układ zestawienia: "+file);
      decimal? gross=null; bool grossSeen=false;
      foreach(var kv in rows.Where(k=>k.Key>1).OrderBy(k=>k.Key)) { var c=Cells(kv.Value); var desc=Text(At(c,8)); if(Regex.IsMatch(desc,@"utarg\s+z\s+ca[łl]ego\s+dnia",RegexOptions.IgnoreCase)) { if(grossSeen)throw new InvalidDataException("Dwa dzienne utargi: "+file); grossSeen=true; gross=Num(At(c,9)); }
        for(int j=0;j<2;j++) { int col=j==0?1:8; string text=Text(At(c,col)); // Scan every item row, even if a subtotal appeared earlier in either channel.
          if(!IsMarked(text))continue;
          decimal price=Value(At(c,col+1)); if(price<=0||price!=Round(price))throw new InvalidDataException("Brak poprawnej ceny sprzedaży (wiersz "+kv.Key+"): "+file);
          if((j==0&&new[]{3,4,5}.Any(k=>Value(At(c,k))!=0))||(j==1&&Value(At(c,10))!=0))throw new InvalidDataException("Dodatkowe kwoty w wierszu telefonu – sprawdź ręcznie: "+text);
          r.Sales.Add(new TfSale{Phone=text,Day=r.Day,Employee=r.Employee,Payment=j==0?"Gotówka":"Karta",Price=price,Source=file});
        }
      }
      if(!gross.HasValue||gross<0||gross.Value!=Round(gross.Value))throw new InvalidDataException("Brak poprawnego utargu całego dnia: "+file); r.Gross=gross.Value; var checkedAmount=r.Adjusted; return r;
    }
    static XElement Split(XElement e,string attr,int index) { int n=Repeated(e,attr); if(n==1)return e; if(index>0){var prior=new XElement(e);prior.SetAttributeValue(T+attr,index);e.AddBeforeSelf(prior);} if(n-index-1>0){var next=new XElement(e);next.SetAttributeValue(T+attr,n-index-1);e.AddAfterSelf(next);} e.SetAttributeValue(T+attr,null);return e; }
    static XElement Select(IEnumerable<XElement> items,string attr,int index) { long pos=1; foreach(var e in items.ToList()){int n=Repeated(e,attr);if(pos<=index&&index<pos+n)return Split(e,attr,(int)(index-pos));pos+=n;} throw new InvalidDataException("Brak komórki/wiersza w szablonie."); }
    static XElement Cell(XElement t,int row,int col) { var r=Select(t.Elements(T+"table-row"),"number-rows-repeated",row);var c=Select(CellNodes(r),"number-columns-repeated",col);if(c.Name!=T+"table-cell")throw new InvalidDataException("Komórka scalona w szablonie."); return c; }
    static void Put(XElement c,object v,string f=null) {
      foreach(var a in new[]{O+"value",O+"value-type",O+"date-value",O+"string-value",O+"currency",T+"formula",CE+"value-type"})c.SetAttributeValue(a,null);c.Elements(X+"p").Remove();
      if(v is decimal){var s=((decimal)v).ToString(Inv);c.SetAttributeValue(O+"value-type","float");c.SetAttributeValue(O+"value",s);c.Add(new XElement(X+"p",s.Replace('.',',')));}else{c.SetAttributeValue(O+"value-type","string");c.Add(new XElement(X+"p",v.ToString()));}
      if(!string.IsNullOrEmpty(f))c.SetAttributeValue(T+"formula",f);
    }
    static void Adj(XElement t,int i,int j,decimal delta,string extra="") {var c=Cell(t,i,j);var f=Formula(c);if(f==""||!Num(c).HasValue)throw new InvalidDataException("Brak formuły podsumowania.");Put(c,Value(c)+delta,f+extra);}
    static void AddLine(XElement table,object[] vals,Dictionary<int,string> formulas=null) {var row=new XElement(T+"table-row");table.Add(row);for(int j=0;j<vals.Length;j++){var c=new XElement(T+"table-cell");row.Add(c);string f=null;if(formulas!=null)formulas.TryGetValue(j,out f);Put(c,vals[j],f);} }
    public static Dictionary<string,decimal> Export(string input,IList<TfReport> reports,string output,decimal? threshold) {
      var p=Payroll(input);var t=p.Table;var rr=Rows(t,72); if(Sheets(p.Doc).Any(s=>(string)s.Attribute(T+"name")=="Telefactory")||Text(At(Cells(rr[41]),1))!="")throw new InvalidDataException("Plik zawiera już rozliczenie lub zajęty wiersz 41 – wybierz oryginał.");
      output=Path.GetFullPath(output);if(string.Equals(output,p.Path,StringComparison.OrdinalIgnoreCase)||!output.EndsWith(".ods",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Zapisz jako nowy plik ODS.");
      var unique=new HashSet<string>();var imeis=new HashSet<string>();var sales=new List<TfSale>();var totals=p.People.ToDictionary(q=>q.Name,q=>0m);var diffs=p.People.ToDictionary(q=>q.Name,q=>0m);var bonuses=p.People.ToDictionary(q=>q.Name,q=>0m);
      if(reports.All(r=>r.Sales.Count==0))throw new InvalidDataException("Brak telefonów Telefactory.");
      foreach(var r in reports.Where(q=>q.Sales.Count>0)) {
        if(!unique.Add(r.Day.ToString("yyyy-MM-dd")+"|"+r.Employee))throw new InvalidDataException("Powtórzony dzień i pracownik: "+r.Source);
        var per=p.People.SingleOrDefault(q=>q.Name==r.Employee);int i;if(per==null||!p.Days.TryGetValue(r.Day,out i))throw new InvalidDataException("Nie znaleziono daty lub pracownika: "+r.Source);
        var who=Text(At(Cells(rr[i]),per.Who));if(!Regex.IsMatch(who,"^"+Regex.Escape(per.Name)+@"(?:\s|$)",RegexOptions.IgnoreCase))throw new InvalidDataException("Pracownik nie jest przypisany do dnia: "+r.Source);
        var turn=At(Cells(rr[i]),per.Turnover);var bonus=At(Cells(rr[i]),per.Bonus);decimal prev=Value(turn); if(prev!=0m&&prev!=r.Gross&&prev!=r.Adjusted)throw new InvalidDataException("Utarg nie pasuje do raportu ani skorygowanej kwoty: "+r.Source);
        if(Formula(turn)!=""||Formula(bonus)=="")throw new InvalidDataException("Nieoczekiwany układ formuł premii.");
        decimal next=prev!=0&&(!threshold.HasValue||r.Adjusted>threshold.Value)?r.Adjusted:0m,newBonus=next*.03m;
        diffs[per.Name]+=next-prev;bonuses[per.Name]+=newBonus-Value(bonus);
        foreach(var s in r.Sales){if(s.Imei!=""&&!imeis.Add(s.Imei))throw new InvalidDataException("Powtórzony IMEI: "+s.Imei);totals[per.Name]+=s.Commission;sales.Add(s);}
        var bf=Formula(bonus); if(next!=0||Num(turn).HasValue)Put(Cell(t,i,per.Turnover),next);Put(Cell(t,i,per.Bonus),newBonus,bf);
      }
      var detail=new XElement(T+"table",new XAttribute(T+"name","Telefactory")); t.Parent.Add(detail);detail.Add(new XElement(T+"table-column",new XAttribute(T+"number-columns-repeated",9)));
      AddLine(detail,new object[]{"Data","Pracownik","Telefon / IMEI","Płatność","Sprzedaż (PLN)","Zakup (PLN)","Zysk (PLN)","Prowizja 10% (PLN)","Plik źródłowy"});
      var refs=p.People.ToDictionary(q=>q.Name,q=>new List<string>());for(int k=0;k<sales.Count;k++){var s=sales[k];int i=k+2;AddLine(detail,new object[]{s.Day.ToString("dd.MM.yyyy"),s.Employee,s.Phone,s.Payment,s.Price,s.Cost.Value,s.Price-s.Cost.Value,s.Commission,s.Source},new Dictionary<int,string>{{6,"of:=[.E"+i+"]-[.F"+i+"]"},{7,"of:=ROUND([.G"+i+"]*0.1;2)"}});refs[s.Employee].Add("[Telefactory.H"+i+"]");}
      Put(Cell(t,41,1),"Prowizja Telefactory");decimal all=0,first=0;
      foreach(var q in p.People){Adj(t,35,q.Turnover,diffs[q.Name]);Adj(t,35,q.Bonus,bonuses[q.Name]);Put(Cell(t,41,q.Payout),totals[q.Name],refs[q.Name].Count>0?"of:="+string.Join("+",refs[q.Name]):null);var delta=bonuses[q.Name]+totals[q.Name];all+=delta;var letter=q.Payout==2?"B":"D";Adj(t,38,q.Payout,delta,"+[."+letter+"41]");if(q.Payout==2)first=delta;}
      Adj(t,40,2,first);Adj(t,38,3,all);Adj(t,38,9,diffs.Values.Sum());Put(Cell(t,41,3),totals.Values.Sum(),"of:=[.B41]+[.D41]");
      string tmp=Path.Combine(Path.GetDirectoryName(output),Guid.NewGuid().ToString("N")+".ods");try{using(var zin=ZipFile.OpenRead(p.Path))using(var zout=ZipFile.Open(tmp,ZipArchiveMode.Create)){foreach(var e in zin.Entries){var ne=zout.CreateEntry(e.FullName,e.FullName=="mimetype"?CompressionLevel.NoCompression:CompressionLevel.Optimal);using(var dest=ne.Open()){if(e.FullName=="content.xml")p.Doc.Save(dest,SaveOptions.DisableFormatting);else using(var src=e.Open())src.CopyTo(dest);}}}if(File.Exists(output))File.Replace(tmp,output,null);else File.Move(tmp,output);}finally{if(File.Exists(tmp))File.Delete(tmp);}return totals;
    }
  }
}
