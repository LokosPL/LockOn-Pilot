import tkinter as tk
from tkinter import ttk, filedialog, messagebox, simpledialog
from decimal import InvalidOperation
from pathlib import Path
from telefactory import payroll, scan, export, money, ZERO

class App(tk.Tk):
    def __init__(self):
        super().__init__(); self.title('LockON • Rozliczenia Telefactory'); self.geometry('1120x650'); self.minsize(850,500)
        self.pay=None; self.reports=[]; self.sales=[]
        body=ttk.Frame(self,padding=18); body.pack(fill='both',expand=True)
        ttk.Label(body,text='Rozliczenia Telefactory',font=('Segoe UI',22,'bold')).pack(anchor='w')
        ttk.Label(body,text='Wybierz plik wypłat, zaimportuj zestawienia i wprowadź koszty zakupu.').pack(anchor='w',pady=(4,14))
        top=ttk.Frame(body); top.pack(fill='x'); ttk.Button(top,text='1. Wybierz plik wypłat ODS',command=self.choose).pack(side='left')
        ttk.Button(top,text='2. Dodaj zestawienia ODS',command=self.load).pack(side='left',padx=8)
        ttk.Button(top,text='Wyczyść import',command=self.clear).pack(side='left')
        self.file=ttk.Label(body,text='Nie wybrano pliku wypłat.'); self.file.pack(anchor='w',pady=8)
        frame=ttk.Frame(body); frame.pack(fill='both',expand=True)
        cols=('date','name','phone','pay','sale','cost','profit','fee'); self.tree=ttk.Treeview(frame,columns=cols,show='headings',selectmode='browse')
        titles=['Data','Pracownik','Telefon / IMEI','Płatność','Sprzedaż','Zakup','Zysk','Prowizja 10%']; widths=[90,90,310,75,90,90,90,105]
        for c,title,w in zip(cols,titles,widths): self.tree.heading(c,text=title); self.tree.column(c,width=w,minwidth=60,anchor='w' if c in ('phone','name') else 'center',stretch=c=='phone')
        scroll=ttk.Scrollbar(frame,orient='vertical',command=self.tree.yview); self.tree.configure(yscrollcommand=scroll.set); scroll.pack(side='right',fill='y'); self.tree.pack(fill='both',expand=True); self.tree.bind('<Double-1>',lambda e:self.cost())
        toolbar=ttk.Frame(body); toolbar.pack(fill='x',pady=12); ttk.Button(toolbar,text='3. Wpisz / popraw cenę zakupu',command=self.cost).pack(side='left'); self.summary=ttk.Label(toolbar,text=''); self.summary.pack(side='right')
        bottom=ttk.Frame(body); bottom.pack(fill='x'); ttk.Label(bottom,text='Próg dzienny 3% (PLN, opcjonalny):').pack(side='left'); self.threshold=ttk.Entry(bottom,width=12); self.threshold.pack(side='left',padx=6)
        ttk.Button(bottom,text='4. Zapisz kopię wypłat ODS',command=self.save).pack(side='right')
        ttk.Label(body,text='Próg pusty: zachowuje kwalifikację wynikającą z dotychczas wpisanych utargów. Oryginał nie jest zmieniany.').pack(anchor='w',pady=(8,0)); self.refresh()
    def choose(self):
        path=filedialog.askopenfilename(filetypes=[('Arkusz ODS','*.ods')]);
        if not path:return
        try:p=payroll(path)
        except Exception as e:messagebox.showerror('Nie można otworzyć',str(e));return
        if self.reports and not messagebox.askyesno('Zmiana pliku','Zmiana pliku wypłat usunie bieżący import. Kontynuować?'):return
        self.pay=p; self.clear(False); self.file.configure(text=Path(path).name)
    def clear(self,ask=True):
        if ask and self.reports and not messagebox.askyesno('Wyczyść','Usunąć wczytane zestawienia i wpisane koszty?'):return
        self.reports=[]; self.sales=[]; self.refresh()
    def load(self):
        if not self.pay:messagebox.showinfo('Wybierz plik','Najpierw wybierz plik wypłat.');return
        paths=filedialog.askopenfilenames(filetypes=[('Arkusz ODS','*.ods')]); errors=[]; total=0
        for path in paths:
            try:
                r=scan(path,self.pay.people)
                if r.day not in self.pay.dates:raise ValueError('Data spoza miesiąca wypłat.')
                if any((x.day,x.name)==(r.day,r.name) for x in self.reports):raise ValueError('Zestawienie pracownika z tego dnia jest już wczytane.')
                self.reports.append(r); self.sales.extend(r.sales); total+=len(r.sales)
            except Exception as e:errors.append(f'{Path(path).name}: {e}')
        self.refresh()
        if paths:messagebox.showinfo('Import',f'Wykryto {total} nowych telefonów.'+('\n\nPominięte pliki:\n'+'\n'.join(errors) if errors else ''))
    def refresh(self):
        self.tree.delete(*self.tree.get_children()); total=ZERO; pending=0
        def fmt(n):return f'{n:.2f}'.replace('.',',')+' zł'
        for i,s in enumerate(self.sales):
            if s.cost is None:pending+=1; co=pr=fee='—'
            else:co=fmt(s.cost); pr=fmt(s.price-s.cost); fee=fmt(s.commission); total+=s.commission
            self.tree.insert('', 'end', iid=str(i),values=(s.day.strftime('%d.%m.%Y'),s.name,s.phone,s.payment,fmt(s.price),co,pr,fee))
        self.summary.configure(text=f'Pliki: {len(self.reports)}  |  Telefony: {len(self.sales)}  |  Brakuje cen: {pending}  |  Prowizja: {fmt(total)}')
    def cost(self):
        selected=self.tree.selection()
        if not selected:return
        i=int(selected[0]); s=self.sales[i]; value=simpledialog.askstring('Cena zakupu',f'{s.phone}\nSprzedaż: {s.price} zł\nWpisz cenę zakupu w PLN:',initialvalue=str(s.cost) if s.cost is not None else '',parent=self)
        if value is None:return
        try:
            cost=money(value)
            if cost>s.price:raise ValueError('Sprzedaż ze stratą wymaga uzgodnienia prowizji. Nie zapisano ceny.')
        except (ValueError,InvalidOperation) as e:messagebox.showerror('Nieprawidłowa cena',str(e));return
        s.cost=cost; self.refresh(); self.tree.selection_set(str(i)); self.tree.see(str(i))
    def save(self):
        if not self.pay or not self.sales:return
        if any(s.cost is None for s in self.sales):messagebox.showerror('Brak cen','Uzupełnij wszystkie ceny zakupu.');return
        try:threshold=money(self.threshold.get()) if self.threshold.get().strip() else None
        except (ValueError,InvalidOperation):messagebox.showerror('Próg','Wpisz prawidłowy próg.');return
        if threshold is None and not messagebox.askyesno('Sprawdź próg','Nie podano progu. Program zachowa kwalifikację dotychczasowych utargów. Sprawdź, czy po korekcie nadal przekraczają próg. Kontynuować?'):return
        path=filedialog.asksaveasfilename(defaultextension='.ods',filetypes=[('Arkusz ODS','*.ods')],initialfile=self.pay.path.stem+' - Telefactory.ods')
        if not path:return
        try:totals=export(self.pay,self.reports,path,threshold)
        except Exception as e:messagebox.showerror('Nie zapisano',str(e));return
        messagebox.showinfo('Zapisano kopię','Prowizje:\n'+'\n'.join(f'{k}: {v:.2f} zł' for k,v in totals.items())+'\n\nOtwórz zapisany plik w LibreOffice i zweryfikuj rozliczenie.')

if __name__=='__main__':App().mainloop()
