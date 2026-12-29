using System; using System.IO; using System.IO.Compression; using System.Linq; using System.Collections.Generic; using System.Xml.Linq; using LockOn5;
class Tests {
  static readonly XNamespace T="urn:oasis:names:tc:opendocument:xmlns:table:1.0", O="urn:oasis:names:tc:opendocument:xmlns:office:1.0", X="urn:oasis:names:tc:opendocument:xmlns:text:1.0";
  static void Assert(bool b,string text){if(!b)throw new Exception(text);}
  static XElement Make(string name,int rows,int cols){return new XElement(T+"table",new XAttribute(T+"name",name),Enumerable.Range(0,rows).Select(_=>new XElement(T+"table-row",Enumerable.Range(0,cols).Select(__=>new XElement(T+"table-cell")))));}
  static XElement At(XElement t,int r,int c){return t.Elements(T+"table-row").ElementAt(r-1).Elements(T+"table-cell").ElementAt(c-1);}
  static void Set(XElement t,int r,int c,object v,string f=null){var el=At(t,r,c);el.Add(new XElement(X+"p",v));if(v is decimal){el.SetAttributeValue(O+"value-type","float");el.SetAttributeValue(O+"value",v);}else el.SetAttributeValue(O+"value-type","string");if(f!=null)el.SetAttributeValue(T+"formula",f);}
  static void Write(string file,XElement t){var d=new XDocument(new XElement(O+"document-content",new XAttribute(XNamespace.Xmlns+"office",O),new XAttribute(XNamespace.Xmlns+"table",T),new XAttribute(XNamespace.Xmlns+"text",X),new XAttribute(XNamespace.Xmlns+"of","urn:oasis:names:tc:opendocument:xmlns:of:1.2"),new XElement(O+"body",new XElement(O+"spreadsheet",t))));using(var z=ZipFile.Open(file,ZipArchiveMode.Create)){using(var e=z.CreateEntry("mimetype",CompressionLevel.NoCompression).Open())using(var w=new StreamWriter(e))w.Write("application/vnd.oasis.opendocument.spreadsheet");using(var e=z.CreateEntry("content.xml").Open())d.Save(e);}}
  static bool Reject(Action a){try{a();return false;}catch(InvalidDataException){return true;}}
  static void Main(){var dir=Path.Combine(Path.GetTempPath(),"lockon-test-"+Guid.NewGuid());Directory.CreateDirectory(dir);try{
    var p=Make("Arkusz1",72,17);Set(p,2,3,"Ala");Set(p,2,4,"Olek");Set(p,2,7,"UTARG Ala");Set(p,2,11,"UTARG Olek");Set(p,3,1,"1.12.2026");Set(p,3,3,"Ala");Set(p,3,7,1000m);Set(p,3,9,30m,"of:=[.G3]*0.03");Set(p,35,1,"Suma");Set(p,35,7,1000m,"of:=SUM([.G3:.G34])");Set(p,35,9,30m,"of:=SUM([.I3:.I34])");Set(p,35,11,0m,"of:=SUM([.K3:.K34])");Set(p,35,13,0m,"of:=SUM([.M3:.M34])");Set(p,38,1,"wypłaty:");Set(p,38,2,30m,"of:=[.I35]");Set(p,38,4,0m,"of:=[.M35]");Set(p,38,3,30m,"of:=[.B40]+[.D38]");Set(p,38,9,1000m,"of:=SUM([.G35];[.K35])");Set(p,40,2,30m,"of:=SUM([.B38:.B39])");var pay=Path.Combine(dir,"wyplaty.ods");Write(pay,p);
    var r=Make("Arkusz1",12,15);Set(r,1,1,"Płatności GOTÓWKĄ nazwa towaru");Set(r,1,8,"Płatności Karta nazwa towaru");Set(r,2,1,"Telefon Telefactor Samsung Galaxy A20E (111111111111111)");Set(r,2,2,549m);Set(r,2,8,"Telefon Iphone 12 pro max 222222222222222 TELEFAKTORY");Set(r,2,9,100m);Set(r,3,1,"Akcesoria");Set(r,3,2,351m);Set(r,4,1,"suma");Set(r,4,8,"suma");Set(r,6,8,"UTARG z calego dnia (gotówka+karta)");Set(r,6,9,1000m);var source=Path.Combine(dir,"01.12.2026 Punkt Ala.ods");Write(source,r);
    var payroll=TfCalc.Payroll(pay);var report=TfCalc.Scan(source,payroll.People);Assert(report.Sales.Count==2&&report.Adjusted==351m,"Import both payment channels");report.Sales[0].Cost=459m;report.Sales[1].Cost=90m;Assert(report.Sales[0].Commission==9m,"Commission");var outp=Path.Combine(dir,"out.ods");Assert(TfCalc.Export(pay,new[]{report},outp,null)["Ala"]==10m,"Total commission");var result=TfCalc.Read(outp);var t=result.Descendants(T+"table").First();Assert((decimal)At(t,3,7).Attribute(O+"value")==351m,"Adjusted turnover");Assert((decimal)At(t,38,2).Attribute(O+"value")==20.53m,"Payout");Assert((decimal)At(t,41,2).Attribute(O+"value")==10m,"Commission summary");Assert(result.Descendants(T+"table").Count()==2,"Detail sheet");Assert((decimal)At(TfCalc.Read(pay).Descendants(T+"table").First(),3,7).Attribute(O+"value")==1000m,"Original untouched");Assert(Reject(()=>TfCalc.Export(pay,new[]{report,report},Path.Combine(dir,"dup.ods"),null)),"Duplicate blocked");Assert(Reject(()=>TfCalc.Export(pay,new[]{report},pay,null)),"Overwrite blocked");var under=Path.Combine(dir,"under.ods");TfCalc.Export(pay,new[]{report},under,400m);Assert((decimal)At(TfCalc.Read(under).Descendants(T+"table").First(),3,7).Attribute(O+"value")==0m,"Threshold");report.Sales[0].Cost=null;Assert(Reject(()=>TfCalc.Export(pay,new[]{report},Path.Combine(dir,"missing.ods"),null)),"Missing cost blocked");
    // Synthetic ODS regression: spelling, inline markup, digit adjacency, post-subtotal rows.
    var variants=Make("Arkusz1",15,15);Set(variants,1,1,"Płatności GOTÓWKĄ nazwa towaru");Set(variants,1,8,"Płatności Karta nazwa towaru");
    Set(variants,2,1,"Telefon TELEFAKTOR AAA");Set(variants,2,2,100m);
    At(variants,2,8).Add(new XElement(X+"p","Telefon BBB 333333333333333",new XElement(X+"s"),new XElement(X+"span","TELEFACTORY")));Set(variants,2,9,200m);
    Set(variants,3,1,"Suma");Set(variants,3,8,"Suma");
    At(variants,4,1).Add(new XElement(X+"p","Telefon CCC ",new XElement(X+"span","TeLe"),new XElement(X+"line-break"),new XElement(X+"span","FaKtOrY")));Set(variants,4,2,300m);
    Set(variants,4,8,"Telefon DDD 444444444444444TELEFAKTORY");Set(variants,4,9,400m);
    Set(variants,5,8,"Telefon EEE TELE-FACTOR");Set(variants,5,9,50m);
    Set(variants,6,1,"Telefon bez oznaczenia");Set(variants,6,2,50m);Set(variants,6,8,"Telefaktoryczny opis");Set(variants,6,9,50m);
    Set(variants,8,8,"UTARG z calego dnia (gotówka+karta)");Set(variants,8,9,1150m);
    var variantFile=Path.Combine(dir,"02.12.2026 Punkt Ala.ods");Write(variantFile,variants);
    var vr=TfCalc.Scan(variantFile,payroll.People);Assert(vr.Sales.Count==5&&vr.Adjusted==100m,"Marker variants and rows after subtotal");
    Assert(vr.Sales.Any(x=>x.Phone.Contains("333333333333333 TELEFACTORY")&&x.Payment=="Karta"),"ODS explicit spaces");
    Assert(vr.Sales.Any(x=>x.Phone.Contains("TeLe FaKtOrY")&&x.Payment=="Gotówka"),"ODS line break and span");
    Assert(vr.Sales.Any(x=>x.Imei=="444444444444444"),"Marker adjacent to IMEI");
    // Two employees with independently placed cash/card section headers.
    var m=Make("Arkusz1",15,15);Set(m,1,1,"Płatności GOTÓWKĄ nazwa towaru");Set(m,1,8,"Płatności Karta nazwa towaru");
    Set(m,2,1,"Ala 9-14");Set(m,2,8,"Ala 9-14");Set(m,3,1,"Telefon Telefactor 555555555555555");Set(m,3,2,549m);Set(m,3,8,"Akcesoria");Set(m,3,9,200m);
    Set(m,4,1,"Ala Serwis");Set(m,4,2,200m);Set(m,4,8,"Telefon 666666666666666 TELEFAKTORY");Set(m,4,9,100m);
    Set(m,5,1,"Olek 14–19");Set(m,5,8,"Olek akcesoria");Set(m,5,9,51m); // product description does not switch employee
    Set(m,6,1,"Telefon Telefactory 777777777777777");Set(m,6,2,400m);Set(m,6,8,"Olek 14:00-19:00");
    Set(m,7,1,"Akcesoria");Set(m,7,3,150m);Set(m,7,8,"Telefon Telefactor 888888888888888");Set(m,7,9,200m);
    Set(m,8,8,"Akcesoria");Set(m,8,10,50m);Set(m,10,1,"Suma");Set(m,10,2,1149m);Set(m,10,3,150m);Set(m,10,8,"Suma");Set(m,10,9,551m);Set(m,10,10,50m);
    Set(m,11,1,"w kasie było");Set(m,11,2,9999m);Set(m,12,8,"UTARG z calego dnia (gotówka+karta)");Set(m,12,9,1900m);
    var mf=Path.Combine(dir,"01.12.2026 Punkt Ala Olek.ods");Write(mf,m);
    var both=TfCalc.ScanAll(mf,payroll.People);Assert(both.Count==2&&both.All(q=>q.Shared),"Shared shift recognition");
    var ala=both.Single(q=>q.Employee=="Ala");var olek=both.Single(q=>q.Employee=="Olek");
    Assert(ala.Gross==1100m&&olek.Gross==800m&&ala.Sales.Count==2&&olek.Sales.Count==2,"Separate item totals and employee attribution");
    Assert(ala.Sales.Any(q=>q.Imei=="666666666666666"&&q.Payment=="Karta")&&olek.Sales.Any(q=>q.Imei=="777777777777777"&&q.Payment=="Gotówka"),"Independent cash/card headings");
    ala.Sales[0].Cost=459m;ala.Sales[1].Cost=90m;olek.Sales[0].Cost=350m;olek.Sales[1].Cost=100m;
    // The payroll already excludes a service amount for Ala; never silently double-deduct.
    var mp=new XElement(p);
    Action<int,int,object,string> change=(i,j,v,f)=>{At(mp,i,j).RemoveAll();Set(mp,i,j,v,f);};
    change(3,3,"Ala 1",null);change(3,4,"Olek 2",null);change(3,7,900m,null);change(3,9,27m,"of:=[.G3]*0.03");change(3,11,800m,null);change(3,13,24m,"of:=[.K3]*0.03");
    change(35,7,900m,"of:=SUM([.G3:.G34])");change(35,9,27m,"of:=SUM([.I3:.I34])");change(35,11,800m,"of:=SUM([.K3:.K34])");change(35,13,24m,"of:=SUM([.M3:.M34])");
    change(38,2,27m,"of:=[.I35]");change(38,4,24m,"of:=[.M35]");change(38,3,51m,"of:=[.B40]+[.D38]");change(38,9,1700m,"of:=SUM([.G35];[.K35])");change(40,2,27m,"of:=SUM([.B38:.B39])");
    var mixPay=Path.Combine(dir,"mix-pay.ods");Write(mixPay,mp);var mixPayroll=TfCalc.Payroll(mixPay);
    var preview=TfCalc.Preview(mixPayroll,both);Assert(preview[0].NeedsChoice&&!preview[0].Corrected.HasValue&&preview[1].Corrected==200m,"Explicit mismatch and automatic correction");
    Assert(Reject(()=>TfCalc.Export(mixPay,both,Path.Combine(dir,"unconfirmed.ods"),null)),"Unconfirmed mismatch blocks export");
    ala.Choice=TfChoice.Deduct;ala.ChoicePrevious=900m;var mixOutput=Path.Combine(dir,"mix-out.ods");var mixTotals=TfCalc.Export(mixPay,both,mixOutput,null);
    Assert(mixTotals["Ala"]==10m&&mixTotals["Olek"]==15m,"Separate commissions");
    var mt=TfCalc.Read(mixOutput).Descendants(T+"table").First();
    Assert((decimal)At(mt,3,7).Attribute(O+"value")==251m&&(decimal)At(mt,3,11).Attribute(O+"value")==200m,"Corrected individual payroll turnover");
    Assert((decimal)At(mt,38,2).Attribute(O+"value")==17.53m&&(decimal)At(mt,38,4).Attribute(O+"value")==21m,"Separate payouts");
    ala.Choice=TfChoice.AlreadyAdjusted;var already=Path.Combine(dir,"already.ods");TfCalc.Export(mixPay,both,already,null);
    Assert((decimal)At(TfCalc.Read(already).Descendants(T+"table").First(),3,7).Attribute(O+"value")==900m,"Keep already manually adjusted turnover");
    ala.ChoicePrevious=901m;Assert(!TfCalc.Preview(mixPayroll,both)[0].Corrected.HasValue,"Stale decision rejected");
    var broken=new XElement(m);At(broken,2,8).RemoveAll();var bad=Path.Combine(dir,"03.12.2026 Punkt Ala Olek.ods");Write(bad,broken);
    Assert(Reject(()=>TfCalc.ScanAll(bad,payroll.People)),"Missing section never guesses employee");
    Console.WriteLine("Telefactory integration tests passed.");
  }finally{Directory.Delete(dir,true);}}
}

