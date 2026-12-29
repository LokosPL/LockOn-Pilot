using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace LockOn5 {
  // A persistent page of the main window, not a separate form.
  internal sealed class TelefactoryPage : UserControl {
    TfPayroll pay; readonly List<TfReport> reports=new List<TfReport>(); readonly List<TfSale> sales=new List<TfSale>();
    List<TfAdjustment> plans=new List<TfAdjustment>();
    readonly Label file=Ui.Lbl("Nie wybrano pliku wypłat.",9,false,true), status=Ui.Lbl("",9,false,true);
    readonly Label reportCount=Ui.Lbl("0",18,true), phoneCount=Ui.Lbl("0",18,true), commission=Ui.Lbl("0,00 zł",18,true);
    readonly DataGridView grid=new DataGridView(), correction=new DataGridView(); readonly TextBox threshold=new TextBox();
    readonly Button select,load,clear,save,phonesTab,correctionTab;
    readonly Panel content=new Panel{Dock=DockStyle.Fill,BackColor=Color.Transparent}; readonly Label hint=Ui.Lbl("",9,false,true);
    bool busy,dirty,rebuilding;
    const string Choose="Wybierz…", Deduct="Odejmij od wypłat", Already="Już odjęto", Automatic="Automatycznie";
    static readonly CultureInfo Pl=CultureInfo.GetCultureInfo("pl-PL");
    static string Zl(decimal n){return n.ToString("N2",Pl)+" zł";}
    static string Money(decimal n){return n.ToString("N2",Pl);}
    public bool HasPending { get {return busy||dirty;} }
    public bool IsBusy { get {return busy;} }
    public bool Editing { get {return grid.IsCurrentCellInEditMode||correction.IsCurrentCellInEditMode;} }
    public TelefactoryPage(){
      Name="TelefactoryPage";AccessibleName="Rozliczenia Telefactory";Dock=DockStyle.Fill;Margin=new Padding(0);BackColor=Color.Transparent;
      var root=Ui.Table("100%","76 70 42 100% 48 32"); Controls.Add(root);
      var toolbar=Ui.Table("32% 38% 30%","40 24");
      select=Ui.Btn("Wybierz plik wypłat",Kind.Secondary,async()=>await ChoosePayroll(),"file");
      load=Ui.Btn("Dodaj zestawienia",Kind.Primary,async()=>await Import(),"folder");
      clear=Ui.Btn("Wyczyść import",Kind.Secondary,Clear);clear.Margin=new Padding(0);
      toolbar.At(select,0,0);toolbar.At(load,1,0);toolbar.At(clear,2,0);toolbar.At(file,0,1,3);
      var toolbarCard=Ui.CardOf(toolbar,6);toolbarCard.Margin=new Padding(0,0,0,Ui.S(6));root.At(toolbarCard,0,0);
      var metrics=Ui.Table("32% 32% 36%","100%");
      Metric(metrics,0,"Zestawienia / zmiany",reportCount);Metric(metrics,1,"Telefony Telefactory",phoneCount);Metric(metrics,2,"Prowizja 10%",commission);
      root.At(metrics,0,1);
      var tabs=Ui.Table("150 186 100%","100%");
      phonesTab=Ui.Btn("Telefony",Kind.Seg,()=>ShowSection(false));
      correctionTab=Ui.Btn("Korekta utargu",Kind.Seg,()=>ShowSection(true));
      tabs.At(phonesTab,0,0);tabs.At(correctionTab,1,0);tabs.At(hint,2,0);root.At(tabs,0,2);
      SetGrid(grid,"Data",72,"Pracownik",80,"Telefon / IMEI",220,"Płatność",70,"Sprzedaż",83,"Zakup (zł)",86,"Zysk",80,"Prowizja",83);
      grid.AccessibleName="Lista sprzedanych telefonów";grid.Columns[5].ReadOnly=false;
      grid.Columns[5].ToolTipText="Wpisz cenę zakupu, np. 459,00. Enter zapisuje wartość.";
      grid.CellValidating+=ValidateCost;grid.CellEndEdit+=EndCost;
      grid.CellDoubleClick+=(s,e)=>{if(e.RowIndex>=0&&e.ColumnIndex>=0){grid.CurrentCell=grid.Rows[e.RowIndex].Cells[5];grid.BeginEdit(true);}};
      SetGrid(correction,"Data",72,"Pracownik",80,"Z raportu",92,"Telefony",85,"W wypłatach",92,"Po korekcie*",94,"Sposób rozliczenia",168);
      correction.AccessibleName="Korekty utargu pracowników";correction.Columns[6].ReadOnly=false;
      correction.CurrentCellDirtyStateChanged+=(s,e)=>{if(correction.IsCurrentCellDirty)correction.CommitEdit(DataGridViewDataErrorContexts.Commit);};
      correction.CellValueChanged+=ChangeChoice;
      correction.DataError+=(s,e)=>{e.ThrowException=false;Tell("Wybierz sposób rozliczenia z listy.");};
      content.Controls.Add(correction);content.Controls.Add(grid);var tableCard=Ui.CardOf(content,8);tableCard.Margin=new Padding(0,Ui.S(4),0,Ui.S(6));root.At(tableCard,0,3);
      var bottom=Ui.Table("190 90 100% 220","100%");
      bottom.At(Ui.Lbl("Próg utargu 3% (opcjonalny)",9,false,true),0,0);bottom.At(Ui.Box(threshold),1,0);
      bottom.At(Ui.Lbl("* Próg stosowany przy zapisie.",8.5f,false,true),2,0);
      save=Ui.Btn("Zapisz kopię wypłat",Kind.Primary,async()=>await Save(),"download");save.Margin=new Padding(0);bottom.At(save,3,0);root.At(bottom,0,4);root.At(status,0,5);
      threshold.TextChanged+=(s,e)=>{if(reports.Count>0)dirty=true;};
      ShowSection(false);Tell("Wybierz oryginalny plik wypłat, a następnie zestawienia ODS.");RefreshAll();
    }
    void Metric(TableLayoutPanel t,int col,string caption,Label amount){
      var x=Ui.Table("100%","22 100%");x.At(Ui.Lbl(caption,9,false,true),0,0);x.At(amount,0,1);
      var card=Ui.CardOf(x,8);card.Margin=new Padding(0,0,col==2?0:Ui.S(8),Ui.S(6));t.At(card,col,0);
    }
    static void SetGrid(DataGridView g,params object[] cols){
      g.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill;g.MultiSelect=false;g.ScrollBars=ScrollBars.Both;g.ReadOnly=false;g.EditMode=DataGridViewEditMode.EditOnEnter;
      Ui.Grid(g);g.SelectionMode=DataGridViewSelectionMode.CellSelect;
      for(int i=0;i<cols.Length;i+=2)g.Columns.Add(new DataGridViewTextBoxColumn{Name="c"+i/2,HeaderText=(string)cols[i],FillWeight=(int)cols[i+1],MinimumWidth=Ui.S(i==4?70:55),ReadOnly=true,SortMode=DataGridViewColumnSortMode.NotSortable});
    }
    void Tell(string text){status.Text=text;status.AccessibleDescription=text;}
    void ShowSection(bool corrections){
      if(!grid.EndEdit()||!correction.EndEdit())return;
      phonesTab.Tag=!corrections;correctionTab.Tag=corrections;phonesTab.Invalidate();correctionTab.Invalidate();
      grid.Visible=!corrections;correction.Visible=corrections;if(corrections)correction.BringToFront();else grid.BringToFront();
      hint.Text=corrections?"Potwierdź niejednoznaczne kwoty.":"Uzupełnij kolumnę „Zakup (zł)” bezpośrednio w tabeli.";
    }
    void Busy(bool b){busy=b;UseWaitCursor=b;RefreshButtons();}
    void RefreshButtons(){
      int missing=plans.Count(x=>!x.Corrected.HasValue);
      select.Enabled=!busy;load.Enabled=!busy&&pay!=null;clear.Enabled=!busy&&reports.Count>0;
      save.Enabled=!busy&&pay!=null&&sales.Count>0&&sales.All(s=>s.Cost.HasValue)&&missing==0;
      threshold.Enabled=!busy;grid.Enabled=!busy;correction.Enabled=!busy;
      correctionTab.Text=missing>0?"Korekta utargu ("+missing+")":"Korekta utargu";
    }
    bool ConfirmClear(){return !dirty||MessageBox.Show(this,"Usunąć wczytane zestawienia i wprowadzone zmiany?", "Rozliczenia Telefactory",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes;}
    void Clear(){if(busy||!ConfirmClear())return;grid.CancelEdit();correction.CancelEdit();reports.Clear();sales.Clear();plans.Clear();dirty=false;RefreshAll();Tell("Import wyczyszczony.");}
    async Task ChoosePayroll(){
      if(busy||!ConfirmClear())return;
      using(var d=new OpenFileDialog{Title="Wybierz miesięczny plik wypłat",Filter="OpenDocument Spreadsheet (*.ods)|*.ods"}){
        if(d.ShowDialog(this)!=DialogResult.OK)return;Busy(true);
        try{var p=await Task.Run(()=>TfCalc.Payroll(d.FileName));pay=p;reports.Clear();sales.Clear();plans.Clear();dirty=false;file.Text=Path.GetFileName(p.Path);RefreshAll();Tell("Wybierz wszystkie dzienne zestawienia z tego miesiąca.");}
        catch(Exception e){Tell(e.Message);}finally{Busy(false);}
      }
    }
    async Task Import(){
      if(pay==null||busy||!grid.EndEdit()||!correction.EndEdit())return;
      using(var d=new OpenFileDialog{Title="Wybierz zestawienia dzienne",Multiselect=true,Filter="OpenDocument Spreadsheet (*.ods)|*.ods"}){
        if(d.ShowDialog(this)!=DialogResult.OK)return;Busy(true);var errors=new List<string>();int added=0,files=0,shared=0;
        try{
          foreach(var path in d.FileNames){
            try{
              var batch=await Task.Run(()=>TfCalc.ScanAll(path,pay.People));
              var preview=await Task.Run(()=>TfCalc.Preview(pay,reports.Concat(batch).ToList()));
              reports.AddRange(batch);foreach(var r in batch)sales.AddRange(r.Sales);plans=preview;added+=batch.Sum(r=>r.Sales.Count);files++;if(batch.Count>1)shared++;dirty=true;
            }catch(Exception e){errors.Add(Path.GetFileName(path)+": "+e.Message);}
          }
          RefreshAll();int missing=plans.Count(x=>!x.Corrected.HasValue);
          if(missing>0)ShowSection(true);
          Tell("Dodano plików: "+files+", wspólnych zmian: "+shared+", telefonów: "+added+". "+(missing>0?"Potwierdź "+missing+" korekt utargu.":"Uzupełnij ceny zakupu.")+(errors.Count>0?" Pominięto: "+errors.Count+".":""));
          if(errors.Count>0)MessageBox.Show(this,string.Join("\n",errors),"Pominięte pliki",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }finally{Busy(false);}
      }
    }
    void RefreshAll(){
      rebuilding=true;
      try{
        grid.Rows.Clear();foreach(var s in sales){int i=grid.Rows.Add(s.Day.ToString("dd.MM.yyyy"),s.Employee,s.Phone,s.Payment,Zl(s.Price),s.Cost.HasValue?Money(s.Cost.Value):"",s.Cost.HasValue?Zl(s.Price-s.Cost.Value):"—",s.Cost.HasValue?Zl(s.Commission):"—");grid.Rows[i].Tag=s;grid.Rows[i].Cells[2].ToolTipText=s.Phone;}
        correction.Rows.Clear();
        foreach(var x in plans.OrderBy(x=>x.Report.Day).ThenBy(x=>x.Report.Employee)){
          var r=x.Report;int i=correction.Rows.Add(r.Day.ToString("dd.MM.yyyy"),r.Employee,Zl(r.Gross),Zl(x.Phones),Zl(x.Previous),x.Corrected.HasValue?Zl(x.Corrected.Value):"—",r.Sales.Count==0?"Brak telefonów":Automatic);
          var row=correction.Rows[i];row.Tag=x;row.Cells[6].ReadOnly=!x.NeedsChoice;row.Cells[1].ToolTipText=r.Shared?"Wspólna zmiana – osobna sekcja pracownika":"Zmiana pojedyncza";
          if(x.NeedsChoice){
            var cell=new DataGridViewComboBoxCell{FlatStyle=FlatStyle.Flat,ReadOnly=false,DisplayStyle=DataGridViewComboBoxDisplayStyle.DropDownButton};
            cell.Items.Add(Choose);if(x.Previous>=x.Phones)cell.Items.Add(Deduct);cell.Items.Add(Already);row.Cells[6]=cell;
            cell.Value=x.Corrected.HasValue?(r.Choice==TfChoice.Deduct?Deduct:Already):Choose;
            cell.ToolTipText="Wypłaty różnią się od pełnego utargu. Wybierz, czy ceny telefonów zostały już odjęte.";
          }
        }
      }finally{rebuilding=false;}RefreshMetrics();
    }
    void RefreshMetrics(){
      reportCount.Text=reports.Select(r=>r.Source).Distinct(StringComparer.OrdinalIgnoreCase).Count()+" / "+reports.Count;
      phoneCount.Text=sales.Count+"  ·  brak cen: "+sales.Count(s=>!s.Cost.HasValue);
      commission.Text=Zl(sales.Where(s=>s.Cost.HasValue).Sum(s=>s.Commission));RefreshButtons();
    }
    void ValidateCost(object sender,DataGridViewCellValidatingEventArgs e){
      if(rebuilding||e.RowIndex<0||e.ColumnIndex!=5)return;
      var row=grid.Rows[e.RowIndex];var s=row.Tag as TfSale;if(s==null)return;
      var value=Convert.ToString(e.FormattedValue).Trim();decimal? n=null;
      try{if(value!=""){n=TfCalc.Money(value);if(n.Value>s.Price)throw new InvalidDataException("Cena zakupu przekracza cenę sprzedaży.");}if(n!=s.Cost){s.Cost=n;dirty=true;}row.ErrorText="";}
      catch(Exception x){row.ErrorText=x.Message;Tell(x.Message);e.Cancel=true;}
    }
    void EndCost(object sender,DataGridViewCellEventArgs e){
      if(rebuilding||e.RowIndex<0||e.ColumnIndex!=5)return;var row=grid.Rows[e.RowIndex];var s=row.Tag as TfSale;if(s==null)return;
      row.Cells[5].Value=s.Cost.HasValue?Money(s.Cost.Value):"";row.Cells[6].Value=s.Cost.HasValue?Zl(s.Price-s.Cost.Value):"—";row.Cells[7].Value=s.Cost.HasValue?Zl(s.Commission):"—";row.ErrorText="";RefreshMetrics();
    }
    void ChangeChoice(object sender,DataGridViewCellEventArgs e){
      if(rebuilding||e.RowIndex<0||e.ColumnIndex!=6)return;
      var row=correction.Rows[e.RowIndex];var old=row.Tag as TfAdjustment;if(old==null||!old.NeedsChoice)return;
      string value=Convert.ToString(row.Cells[6].Value);
      old.Report.Choice=value==Deduct?TfChoice.Deduct:value==Already?TfChoice.AlreadyAdjusted:TfChoice.Unspecified;
      old.Report.ChoicePrevious=old.Previous;dirty=true;
      try{plans=TfCalc.Preview(pay,reports);var x=plans.Single(q=>q.Report==old.Report);row.Tag=x;row.Cells[5].Value=x.Corrected.HasValue?Zl(x.Corrected.Value):"—";RefreshMetrics();
        Tell(x.Corrected.HasValue?"Zatwierdzono korektę: "+x.Report.Employee+" / "+x.Report.Day.ToString("dd.MM.yyyy")+".":"Wybierz sposób korekty.");}
      catch(Exception ex){Tell(ex.Message);}
    }
    async Task Save(){
      if(busy||pay==null||sales.Count==0||!grid.EndEdit()||!correction.EndEdit()||sales.Any(s=>!s.Cost.HasValue)||plans.Any(x=>!x.Corrected.HasValue))return;
      decimal? limit=null;try{if(threshold.Text.Trim()!="")limit=TfCalc.Money(threshold.Text);}catch(Exception e){Tell(e.Message);return;}
      if(!limit.HasValue&&MessageBox.Show(this,"Nie podano progu. Program zachowa kwalifikację wynikającą z dotychczas wpisanych utargów. Sprawdź, czy po korekcie nadal przekraczają próg. Kontynuować?","Rozliczenia Telefactory",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
      using(var d=new SaveFileDialog{Title="Zapisz nową kopię wypłat",Filter="OpenDocument Spreadsheet (*.ods)|*.ods",DefaultExt="ods",AddExtension=true,FileName=Path.GetFileNameWithoutExtension(pay.Path)+" - Telefactory.ods"}){
        if(d.ShowDialog(this)!=DialogResult.OK)return;
        if(reports.Any(r=>r.Source.Equals(Path.GetFileName(d.FileName),StringComparison.OrdinalIgnoreCase))){Tell("Wybierz inną nazwę niż oryginalne zestawienie.");return;}
        Busy(true);try{var totals=await Task.Run(()=>TfCalc.Export(pay.Path,reports,d.FileName,limit));dirty=false;Tell("Zapisano "+Path.GetFileName(d.FileName)+". "+string.Join(" • ",totals.Select(k=>k.Key+": "+Zl(k.Value))));}
        catch(Exception e){Tell(e.Message);}finally{Busy(false);}
      }
    }
  }
}
