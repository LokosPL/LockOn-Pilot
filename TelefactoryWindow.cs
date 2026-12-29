using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace LockOn5 {
  // Persistent page, with phone costs and affected payroll days visible together.
  internal sealed class TelefactoryPage : UserControl {
    TfPayroll pay; readonly List<TfReport> reports=new List<TfReport>(); readonly List<TfSale> sales=new List<TfSale>();
    List<TfAdjustment> plans=new List<TfAdjustment>();
    readonly Label file=Ui.Lbl("Nie wybrano pliku wypłat.",9,false,true), status=Ui.Lbl("",9,false,true);
    readonly Label reportCount=Ui.Lbl("0",18,true), phoneCount=Ui.Lbl("0",18,true), missingCount=Ui.Lbl("0",18,true), commission=Ui.Lbl("0,00 zł",18,true);
    readonly Label correctionHint=Ui.Lbl("",9,false,true);
    readonly DataGridView grid=new DataGridView(), correction=new DataGridView(); readonly TextBox threshold=new TextBox();
    readonly Button select,load,clear,save,loadPath;
    readonly TextBox payrollPath=new TextBox();
    // Seams for testing the production button/async import flow without automating OS dialogs.
    Func<string> payrollPicker;
    Action<string> payrollError;
    bool busy,dirty,rebuilding,syncing;
    static readonly CultureInfo Pl=CultureInfo.GetCultureInfo("pl-PL");
    static string Zl(decimal n){return n.ToString("N2",Pl)+" zł";}
    static string Money(decimal n){return n.ToString("N2",Pl);}
    public bool HasPending { get {return busy||dirty;} }
    public bool IsBusy { get {return busy;} }
    public bool Editing { get {return grid.IsCurrentCellInEditMode||correction.IsCurrentCellInEditMode;} }
    public TelefactoryPage(){
      Name="TelefactoryPage";AccessibleName="Rozliczenia Telefactory";Dock=DockStyle.Fill;Margin=new Padding(0);BackColor=Color.Transparent;
      var root=Ui.Table("100%","110 70 100% 48 32"); Controls.Add(root);
      var toolbar=Ui.Table("32% 38% 30%","40 34 24");
      payrollPicker=PickPayroll;
      payrollError=message=>MessageBox.Show(DialogOwner(),message,"LockOn Pilot — plik wypłat",MessageBoxButtons.OK,MessageBoxIcon.Warning);
      select=Ui.Btn("Wybierz plik wypłat",Kind.Secondary,async()=>await ChoosePayroll(),"file");
      load=Ui.Btn("Dodaj zestawienia",Kind.Primary,async()=>await Import(),"folder");
      clear=Ui.Btn("Wyczyść import",Kind.Secondary,Clear);clear.Margin=new Padding(0);
      select.Name="SelectPayroll"; select.CausesValidation=false;
      loadPath=Ui.Btn("Wczytaj ze ścieżki",Kind.Secondary,async()=>await ChoosePayrollPath(payrollPath.Text),"file");
      loadPath.Name="LoadPayrollPath";loadPath.CausesValidation=false;loadPath.Margin=new Padding(0);
      payrollPath.Name="PayrollPath";payrollPath.AccessibleName="Ścieżka do pliku wypłat ODS";
      payrollPath.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;loadPath.PerformClick();}};
      var pathBox=Ui.Box(payrollPath);
      var tip=new ToolTip();tip.SetToolTip(payrollPath,"Wklej pełną ścieżkę do pliku .ods lub przeciągnij plik tutaj.");Disposed+=(s,e)=>tip.Dispose();
      payrollPath.TextChanged+=(s,e)=>RefreshButtons();
      toolbar.At(select,0,0);toolbar.At(load,1,0);toolbar.At(clear,2,0);
      toolbar.At(pathBox,0,1,2);toolbar.At(loadPath,2,1);toolbar.At(file,0,2,3);
      EnablePayrollDrop(this);EnablePayrollDrop(toolbar);EnablePayrollDrop(pathBox);EnablePayrollDrop(payrollPath);EnablePayrollDrop(file);
      var toolbarCard=Ui.CardOf(toolbar,6);toolbarCard.Margin=new Padding(0,0,0,Ui.S(6));root.At(toolbarCard,0,0);
      var metrics=Ui.Table("25% 25% 25% 25%","100%");
      Metric(metrics,0,"Wczytane zestawienia",reportCount);Metric(metrics,1,"Wykryte telefony",phoneCount);Metric(metrics,2,"Brak cen zakupu",missingCount);Metric(metrics,3,"Prowizja 10%",commission);
      root.At(metrics,0,1);
      // The calculation section never hides or replaces the list of phones.
      var body=Ui.Table("100%","28 60% 28 40%");
      var title=Ui.Table("42% 58%","100%");
      title.At(Ui.Lbl("Telefony Telefactory",12,true),0,0);
      title.At(Ui.Lbl("Wpisz cenę zakupu w tabeli i naciśnij Enter.",9,false,true),1,0);body.At(title,0,0);
      SetGrid(grid,"Data",72,"Pracownik",80,"Telefon / IMEI",220,"Płatność",70,"Sprzedaż",83,"Zakup (zł)",86,"Zysk",80,"Prowizja",83);
      grid.AccessibleName="Lista sprzedanych telefonów";grid.Columns[5].ReadOnly=false;grid.Columns[5].ToolTipText="Wpisz cenę zakupu, np. 459,00. Enter zapisuje wartość.";
      grid.CellValidating+=ValidateCost;grid.CellValueChanged+=EndCost;grid.CellEndEdit+=EndCost;
      grid.CellDoubleClick+=(s,e)=>{if(e.RowIndex>=0&&e.ColumnIndex>=0){grid.CurrentCell=grid.Rows[e.RowIndex].Cells[5];grid.BeginEdit(true);}};
      Ui.Themed(()=>{grid.Columns[5].DefaultCellStyle.BackColor=Ui.Field; grid.Columns[5].DefaultCellStyle.ForeColor=Ui.Ink;});
      var phoneCard=Ui.CardOf(grid,6);phoneCard.Margin=new Padding(0,0,0,Ui.S(4));body.At(phoneCard,0,1);
      var summaryTitle=Ui.Table("45% 55%","100%");
      summaryTitle.At(Ui.Lbl("Korekta utargu – dni z telefonami",11,true),0,0);summaryTitle.At(correctionHint,1,0);body.At(summaryTitle,0,2);
      SetGrid(correction,"Data",72,"Pracownik",84,"Utarg z wypłat",112,"Sprzedaż telefonów",112,"Odejmij (zł)",100,"Po korekcie*",112,"Status",150);
      correction.AccessibleName="Korekty utargu pracowników";correction.Columns[4].ReadOnly=false;
      correction.Columns[4].ToolTipText="Domyślnie pełna sprzedaż telefonów. Wpisz 0, jeśli kwoty telefonów są już odjęte, albo kwotę jeszcze nieodjętą.";
      correction.CellValidating+=ValidateDeduction;correction.CellValueChanged+=EndDeduction;correction.CellEndEdit+=EndDeduction;
      Ui.Themed(()=>{correction.Columns[4].DefaultCellStyle.BackColor=Ui.Field;correction.Columns[4].DefaultCellStyle.ForeColor=Ui.Ink;});
      var correctionCard=Ui.CardOf(correction,6);correctionCard.Margin=new Padding(0,0,0,Ui.S(4));body.At(correctionCard,0,3);root.At(body,0,2);
      var bottom=Ui.Table("177 90 100% 220","100%");
      bottom.At(Ui.Lbl("Próg premii 3% (opcjonalny)",9,false,true),0,0);bottom.At(Ui.Box(threshold),1,0);
      bottom.At(Ui.Lbl("* Bez progu zachowuje dotychczasową kwalifikację.",8.5f,false,true),2,0);
      save=Ui.Btn("Zapisz kopię wypłat",Kind.Primary,async()=>await Save(),"download");save.Margin=new Padding(0);bottom.At(save,3,0);root.At(bottom,0,3);root.At(status,0,4);
      threshold.TextChanged+=(s,e)=>{if(reports.Count>0)dirty=true;};
      Tell("Wybierz oryginalny plik wypłat ODS, wklej ścieżkę lub przeciągnij plik.");RefreshAll();
    }
    void Metric(TableLayoutPanel t,int col,string caption,Label amount){
      var x=Ui.Table("100%","22 100%");x.At(Ui.Lbl(caption,9,false,true),0,0);x.At(amount,0,1);
      var card=Ui.CardOf(x,8);card.Margin=new Padding(0,0,col==3?0:Ui.S(8),Ui.S(6));t.At(card,col,0);
    }
    static void SetGrid(DataGridView g,params object[] cols){
      g.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill;g.MultiSelect=false;g.ScrollBars=ScrollBars.Both;g.ReadOnly=false;g.EditMode=DataGridViewEditMode.EditOnEnter;
      Ui.Grid(g);g.SelectionMode=DataGridViewSelectionMode.CellSelect;
      for(int i=0;i<cols.Length;i+=2)g.Columns.Add(new DataGridViewTextBoxColumn{Name="c"+i/2,HeaderText=(string)cols[i],FillWeight=(int)cols[i+1],MinimumWidth=Ui.S(i==4?70:55),ReadOnly=true,SortMode=DataGridViewColumnSortMode.NotSortable});
    }
    void Tell(string text){status.Text=text;status.AccessibleDescription=text;}
    void Busy(bool b){busy=b;UseWaitCursor=b;RefreshButtons();}
    void RefreshButtons(){
      select.Enabled=!busy;load.Enabled=!busy&&pay!=null;clear.Enabled=!busy&&reports.Count>0;
      payrollPath.Enabled=!busy;loadPath.Enabled=!busy&&!string.IsNullOrWhiteSpace(payrollPath.Text);
      // Let the save action commit the last edit and guide the user to missing fields.
      save.Enabled=!busy&&pay!=null&&sales.Count>0;
      threshold.Enabled=!busy;grid.Enabled=!busy;correction.Enabled=!busy;
    }
    bool ConfirmClear(){return !dirty||MessageBox.Show(this,"Usunąć wczytane zestawienia i wprowadzone zmiany?", "Rozliczenia Telefactory",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes;}
    void Clear(){if(busy||!ConfirmClear())return;grid.CancelEdit();correction.CancelEdit();reports.Clear();sales.Clear();plans.Clear();dirty=false;RefreshAll();Tell("Import wyczyszczony.");}
    IWin32Window DialogOwner(){return (IWin32Window)FindForm()??this;}
    string ShowPayrollDialog(bool modern){
      using(var d=new OpenFileDialog{
        Title="Wybierz miesięczny plik wypłat (ODS)",Filter="Arkusze wypłat ODS (*.ods)|*.ods",
        AutoUpgradeEnabled=modern,Multiselect=false,CheckFileExists=true,CheckPathExists=true,
        DefaultExt="ods",RestoreDirectory=true,ValidateNames=true}){
        if(pay!=null)d.InitialDirectory=Path.GetDirectoryName(pay.Path);
        // Use the actual top-level application window, not the embedded page.
        return d.ShowDialog(DialogOwner())==DialogResult.OK?d.FileName:null;
      }
    }
    string PickPayroll(){
      // The standard Win32 chooser avoids Windows shell/IFileDialog problems
      // on some installations. Fall back to the modern chooser if it fails.
      try{return ShowPayrollDialog(false);}
      catch(System.Runtime.InteropServices.COMException){return ShowPayrollDialog(true);}
      catch(System.ComponentModel.Win32Exception){return ShowPayrollDialog(true);}
      catch(InvalidOperationException){return ShowPayrollDialog(true);}
    }
    void ReportPayrollError(Exception error){
      var message="Nie udało się wczytać pliku wypłat.\n"+error.GetBaseException().Message+
        "\n\nWybierz oryginalny plik .ods lub wklej jego pełną ścieżkę.";
      Tell("Nie wczytano pliku wypłat: "+error.GetBaseException().Message);
      payrollError(message);
    }
    async Task ChoosePayroll(){
      if(busy)return;
      Busy(true);
      try{
        var path=payrollPicker();
        if(!string.IsNullOrEmpty(path))await OpenPayroll(path);
      }catch(Exception e){ReportPayrollError(e);}finally{Busy(false);}
    }
    async Task ChoosePayrollPath(string path){
      if(busy)return;
      Busy(true);
      try{await OpenPayroll(path);}
      catch(Exception e){ReportPayrollError(e);}finally{Busy(false);}
    }
    async Task OpenPayroll(string path){
      path=(path??"").Trim().Trim('"');
      if(string.IsNullOrWhiteSpace(path))throw new InvalidDataException("Podaj ścieżkę do pliku wypłat.");
      path=Path.GetFullPath(path);
      if(!string.Equals(Path.GetExtension(path),".ods",StringComparison.OrdinalIgnoreCase))
        throw new InvalidDataException("Wybierz plik wypłat w formacie ODS (.ods), nie Excel ani PDF.");
      if(!File.Exists(path))throw new FileNotFoundException("Plik nie istnieje lub nie można go odczytać.",path);
      Tell("Wczytywanie pliku wypłat: "+Path.GetFileName(path)+"…");
      var p=await Task.Run(()=>TfCalc.Payroll(path));
      // A cancellation or invalid new file must not discard a previously loaded payroll.
      if(!ConfirmClear()){Tell("Anulowano zmianę pliku wypłat.");return;}
      grid.CancelEdit();correction.CancelEdit();
      pay=p;reports.Clear();sales.Clear();plans.Clear();dirty=false;
      payrollPath.Text=p.Path;file.Text="Wczytano: "+Path.GetFileName(p.Path);
      file.AccessibleDescription=p.Path;RefreshAll();Tell("Wybierz wszystkie dzienne zestawienia z tego miesiąca.");
    }
    void EnablePayrollDrop(Control c){
      c.AllowDrop=true;
      c.DragEnter+=(s,e)=>{
        var paths=e.Data.GetData(DataFormats.FileDrop) as string[];
        e.Effect=!busy&&paths!=null&&paths.Length==1&&string.Equals(Path.GetExtension(paths[0]),".ods",StringComparison.OrdinalIgnoreCase)?DragDropEffects.Copy:DragDropEffects.None;
      };
      c.DragDrop+=async(s,e)=>{
        var paths=e.Data.GetData(DataFormats.FileDrop) as string[];
        if(paths!=null&&paths.Length==1)await ChoosePayrollPath(paths[0]);
      };
    }
    async Task Import(){
      if(pay==null||busy||!grid.EndEdit()||!correction.EndEdit())return;
      using(var d=new OpenFileDialog{Title="Wybierz zestawienia dzienne",Multiselect=true,Filter="OpenDocument Spreadsheet (*.ods)|*.ods"}){
        if(d.ShowDialog(this)!=DialogResult.OK)return;Busy(true);var errors=new List<string>();
        try{
          foreach(var path in d.FileNames){
            try{
              var batch=await Task.Run(()=>TfCalc.ScanAll(path,pay.People));
              var preview=await Task.Run(()=>TfCalc.Preview(pay,reports.Concat(batch).ToList()));
              reports.AddRange(batch);foreach(var r in batch)sales.AddRange(r.Sales);plans=preview;dirty=true;
            }catch(Exception e){errors.Add(Path.GetFileName(path)+": "+e.Message);}
          }
          RefreshAll();int files=reports.Select(r=>r.Source).Distinct(StringComparer.OrdinalIgnoreCase).Count(),shared=reports.Where(r=>r.Shared).Select(r=>r.Source).Distinct(StringComparer.OrdinalIgnoreCase).Count();
          Tell("Łącznie: "+files+" zestawień, "+shared+" wspólnych zmian, "+sales.Count+" telefonów. "+(sales.Count>0?"Uzupełnij ceny zakupu.":"Brak oznaczonych telefonów.")+(errors.Count>0?" Pominięto plików: "+errors.Count+".":""));
          if(errors.Count>0)MessageBox.Show(this,string.Join("\n",errors),"Pominięte pliki",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }finally{Busy(false);}
      }
    }
    void RefreshAll(){
      rebuilding=true;
      try{
        grid.Rows.Clear();foreach(var s in sales.OrderBy(q=>q.Day).ThenBy(q=>q.Employee)){int i=grid.Rows.Add(s.Day.ToString("dd.MM.yyyy"),s.Employee,s.Phone,s.Payment,Zl(s.Price),s.Cost.HasValue?Money(s.Cost.Value):"",s.Cost.HasValue?Zl(s.Price-s.Cost.Value):"—",s.Cost.HasValue?Zl(s.Commission):"—");grid.Rows[i].Tag=s;grid.Rows[i].Cells[2].ToolTipText=s.Phone;}
        correction.Rows.Clear();
        foreach(var x in plans.Where(q=>q.Report.Sales.Count>0).OrderBy(x=>x.Report.Day).ThenBy(x=>x.Report.Employee)){
          var r=x.Report;int i=correction.Rows.Add(r.Day.ToString("dd.MM.yyyy"),r.Employee,Zl(x.Previous),Zl(x.Phones),x.Deduction.HasValue?Money(x.Deduction.Value):"",x.Corrected.HasValue?Zl(x.Corrected.Value):"—",x.Note);
          var row=correction.Rows[i];row.Tag=x;row.Cells[4].ReadOnly=x.Previous==0;
          row.Cells[1].ToolTipText=r.Shared?"Wspólna zmiana – osobna sekcja pracownika":"Zmiana pojedyncza";
          row.Cells[2].ToolTipText="Pełny utarg z raportu: "+Zl(r.Gross);
          row.Cells[4].ToolTipText="Kwota do odjęcia od wypłat (0–"+Zl(Math.Min(x.Previous,x.Phones))+"). Zmień tylko jeśli część telefonu już odjęto.";
          row.Cells[6].ToolTipText=x.Note+" | Utarg z raportu: "+Zl(r.Gross);
        }
      }finally{rebuilding=false;}RefreshMetrics();
    }
    void RefreshMetrics(){
      reportCount.Text=reports.Select(r=>r.Source).Distinct(StringComparer.OrdinalIgnoreCase).Count().ToString();
      phoneCount.Text=sales.Count.ToString();missingCount.Text=sales.Count(s=>!s.Cost.HasValue).ToString();
      commission.Text=Zl(sales.Where(s=>s.Cost.HasValue).Sum(s=>s.Commission));
      int missing=plans.Count(x=>!x.Corrected.HasValue);
      correctionHint.Text=missing>0?"Uzupełnij "+missing+" niejednoznacznych kwot do odjęcia.":"Odjęcie od utargu w wypłatach. Zmień tylko w razie potrzeby.";
      RefreshButtons();
    }
    static decimal? ReadCost(TfSale s,object value){
      var v=Convert.ToString(value).Trim();if(v=="")return null;
      var n=TfCalc.Money(v);if(n>s.Price)throw new InvalidDataException("Cena zakupu przekracza cenę sprzedaży.");return n;
    }
    static decimal? ReadDeduction(TfAdjustment x,object value){
      var v=Convert.ToString(value).Trim();if(v=="")return null;
      var d=TfCalc.Money(v);if(d>Math.Min(x.Previous,x.Phones))throw new InvalidDataException("Kwota do odjęcia nie może przekraczać utargu ani sumy cen telefonów.");return d;
    }
    void ValidateCost(object sender,DataGridViewCellValidatingEventArgs e){
      if(rebuilding||e.RowIndex<0||e.ColumnIndex!=5)return;
      var row=grid.Rows[e.RowIndex];var s=row.Tag as TfSale;if(s==null)return;
      try{ReadCost(s,e.FormattedValue);row.ErrorText="";}
      catch(Exception x){row.ErrorText=x.Message;Tell(x.Message);e.Cancel=true;}
    }
    void EndCost(object sender,DataGridViewCellEventArgs e){
      if(rebuilding||syncing||e.RowIndex<0||e.ColumnIndex!=5)return;
      var row=grid.Rows[e.RowIndex];var s=row.Tag as TfSale;if(s==null)return;
      // CellValueChanged handles the committed value even when Windows does not
      // raise CellEndEdit for an editor that remains in EditOnEnter mode.
      syncing=true;
      try{
        var n=ReadCost(s,row.Cells[5].Value);if(n!=s.Cost){s.Cost=n;dirty=true;}row.ErrorText="";
        row.Cells[6].Value=s.Cost.HasValue?Zl(s.Price-s.Cost.Value):"—";row.Cells[7].Value=s.Cost.HasValue?Zl(s.Commission):"—";RefreshMetrics();
      }catch(Exception ex){row.ErrorText=ex.Message;Tell(ex.Message);}
      finally{syncing=false;}
    }
    void ValidateDeduction(object sender,DataGridViewCellValidatingEventArgs e){
      if(rebuilding||e.RowIndex<0||e.ColumnIndex!=4)return;
      var row=correction.Rows[e.RowIndex];var x=row.Tag as TfAdjustment;if(x==null||x.Previous==0)return;
      try{ReadDeduction(x,e.FormattedValue);row.ErrorText="";}
      catch(Exception ex){row.ErrorText=ex.Message;Tell(ex.Message);e.Cancel=true;}
    }
    void EndDeduction(object sender,DataGridViewCellEventArgs e){
      if(rebuilding||syncing||e.RowIndex<0||e.ColumnIndex!=4)return;
      var row=correction.Rows[e.RowIndex];var old=row.Tag as TfAdjustment;if(old==null||old.Previous==0)return;
      syncing=true;
      try{
        var d=ReadDeduction(old,row.Cells[4].Value);
        if(d!=old.Deduction){old.Report.ManualDeduction=d;old.Report.ChoicePrevious=old.Previous;dirty=true;}
        plans=TfCalc.Preview(pay,reports);var x=plans.Single(q=>q.Report==old.Report);row.Tag=x;
        // Don't write to the edited cell inside CellValueChanged.
        row.Cells[5].Value=x.Corrected.HasValue?Zl(x.Corrected.Value):"—";row.Cells[6].Value=x.Note;row.ErrorText="";RefreshMetrics();
      }catch(Exception ex){row.ErrorText=ex.Message;Tell(ex.Message);}
      finally{syncing=false;}
    }
    bool FocusMissing(){
      foreach(DataGridViewRow row in grid.Rows){var s=row.Tag as TfSale;if(s!=null&&(!s.Cost.HasValue||row.ErrorText!="")){Tell("Uzupełnij cenę zakupu dla "+s.Phone+".");grid.CurrentCell=row.Cells[5];grid.Focus();grid.BeginEdit(true);return true;}}
      foreach(DataGridViewRow row in correction.Rows){var x=row.Tag as TfAdjustment;if(x!=null&&(!x.Corrected.HasValue||row.ErrorText!="")){Tell("Wpisz kwotę do odjęcia: "+x.Report.Employee+" / "+x.Report.Day.ToString("dd.MM.yyyy")+". 0 oznacza już pomniejszony utarg.");correction.CurrentCell=row.Cells[4];correction.Focus();correction.BeginEdit(true);return true;}}
      return false;
    }
    async Task Save(){
      if(busy||pay==null||sales.Count==0||!grid.EndEdit()||!correction.EndEdit())return;
      foreach(DataGridViewRow row in grid.Rows)EndCost(grid,new DataGridViewCellEventArgs(5,row.Index));
      foreach(DataGridViewRow row in correction.Rows)EndDeduction(correction,new DataGridViewCellEventArgs(4,row.Index));
      if(FocusMissing())return;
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
