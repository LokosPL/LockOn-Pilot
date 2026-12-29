"""LockOn Pilot companion: local ODS payroll correction, no network calls."""
from dataclasses import dataclass
from decimal import Decimal, InvalidOperation, ROUND_HALF_UP
from datetime import datetime
from pathlib import Path
from xml.dom import minidom
from zipfile import ZipFile
import re, os, tempfile

MARK = re.compile(r'\btelefa[ck]tory\b', re.I)
DATE = re.compile(r'(?<!\d)(\d{1,2})[.\-_](\d{1,2})[.\-_](\d{4})(?!\d)')
IMEI = re.compile(r'(?<!\d)\d{15}(?!\d)')
CENT = Decimal('0.01')
ZERO = Decimal(0)


def money(value):
    n = Decimal(str(value).replace(' ', '').replace('\u00a0', '').replace(',', '.'))
    if not n.is_finite() or n < 0 or n != n.quantize(CENT):
        raise ValueError('Podaj nieujemną kwotę z maks. dwoma miejscami po przecinku.')
    return n


def rounded(n):
    return n.quantize(CENT, rounding=ROUND_HALF_UP)


def kids(node, tag):
    return [x for x in node.childNodes if x.nodeName == tag]


def read_ods(path):
    with ZipFile(path) as z:
        info = z.getinfo('content.xml')
        if info.file_size > 32_000_000:
            raise ValueError('Zbyt duży arkusz.')
        data = z.read(info)
    if b'<!DOCTYPE' in data.upper() or b'<!ENTITY' in data.upper():
        raise ValueError('Niedozwolona deklaracja XML.')
    return minidom.parseString(data)


def sheets(doc):
    return kids(doc.getElementsByTagName('office:spreadsheet')[0], 'table:table')


def nodes_at(parent, tag, repeat, limit):
    n = 1
    for x in kids(parent, tag):
        k = int(x.getAttribute(repeat) or 1)
        for i in range(n, min(n+k, limit+1)):
            yield i, x
        n += k
        if n > limit:
            break


def rows(table, limit=500):
    return dict(nodes_at(table, 'table:table-row', 'table:number-rows-repeated', limit))


def cells(row, limit=24):
    # Covered cells count as columns, too.
    result, col = {}, 1
    for x in row.childNodes:
        if x.nodeName not in ('table:table-cell','table:covered-table-cell'):
            continue
        n = int(x.getAttribute('table:number-columns-repeated') or 1)
        for i in range(col, min(col+n,limit+1)):
            result[i] = x
        col += n
        if col > limit:
            break
    return result


def label(cell):
    if cell is None: return ''
    def walk(n):
        return ''.join(walk(x) for x in n.childNodes) if n.nodeType != n.TEXT_NODE else n.data
    return ' '.join(walk(p) for p in kids(cell,'text:p')).strip()


def numeric(cell):
    if cell is None: return None
    if cell.hasAttribute('office:value'):
        n = Decimal(cell.getAttribute('office:value'))
        if not n.is_finite(): raise ValueError('Nieprawidłowa liczba w arkuszu.')
        return n
    v = label(cell)
    if not v: return None
    return money(v)


def date_in(s):
    m = DATE.search(s)
    if not m: raise ValueError('Brak daty DD.MM.RRRR w nazwie/arkuszu: '+s)
    return datetime(int(m[3]),int(m[2]),int(m[1])).date()


@dataclass
class Sale:
    day: object
    name: str
    phone: str
    price: Decimal
    payment: str
    source: str
    row: int
    cost: Decimal | None = None

    @property
    def imei(self):
        m = IMEI.search(self.phone)
        return m[0] if m else ''

    @property
    def commission(self):
        if self.cost is None: raise ValueError('Brak ceny zakupu.')
        if self.cost > self.price: raise ValueError('Sprzedaż ze stratą wymaga uzgodnienia prowizji: '+self.phone)
        return rounded((self.price-self.cost)*Decimal('.10'))


@dataclass
class Report:
    day: object
    name: str
    gross: Decimal
    sales: list
    source: str

    @property
    def adjusted(self):
        n = self.gross - sum((s.price for s in self.sales), ZERO)
        if n < 0: raise ValueError('Sprzedaż telefonów przekracza utarg.')
        return n


@dataclass
class Payroll:
    path: Path
    doc: object
    table: object
    people: dict
    dates: dict


def payroll(path):
    d=read_ods(path); t=sheets(d)[0]; rr=rows(t)
    h=cells(rr[2]); people={label(h[3]):(3,7,9,2), label(h[4]):(4,11,13,4)}
    if len(people)!=2 or not all(people) or any(not label(h[c]).upper().startswith('UTARG') for c in (7,11)):
        raise ValueError('Nieobsługiwany układ pliku wypłat (oczekiwano kolumn G i K).')
    dates={}
    for i in range(3,35):
        c=cells(rr[i]).get(1)
        if not label(c): continue
        day=date_in(label(c))
        if day in dates: raise ValueError('Powtórzona data w pliku wypłat.')
        dates[day]=i
    if label(cells(rr[35]).get(1)).casefold()!='suma' or not label(cells(rr[38]).get(1)).casefold().startswith('wypłaty'):
        raise ValueError('Nieobsługiwany układ podsumowania wypłat.')
    return Payroll(Path(path),d,t,people,dates)


def scan(path, people):
    path=Path(path); day=date_in(path.stem)
    names=[p for p in people if re.search(r'(?<!\w)'+re.escape(p)+r'(?!\w)',path.stem,re.I)]
    if len(names)!=1: raise ValueError('Nazwa pliku musi zawierać dokładnie jedno imię pracownika: '+path.name)
    name=names[0]; doc=read_ods(path); rr=rows(sheets(doc)[0]); h=cells(rr[1])
    if not ('gotówk' in label(h.get(1)).casefold() and 'karta' in label(h.get(8)).casefold()):
        raise ValueError('Nieobsługiwany układ zestawienia: '+path.name)
    sales=[]; gross=None; stop={1:False,8:False}
    for i,row in rr.items():
        if i==1: continue
        c=cells(row)
        if 'utarg z calego dnia' in label(c.get(8)).casefold() or 'utarg z całego dnia' in label(c.get(8)).casefold():
            if gross is not None: raise ValueError('Więcej niż jeden dzienny utarg: '+path.name)
            gross=numeric(c.get(9))
        for col,pricecol,channel in [(1,2,'Gotówka'),(8,9,'Karta')]:
            desc=label(c.get(col))
            if desc.casefold()=='suma': stop[col]=True
            if stop[col]: continue
            if not desc: continue
            if MARK.search(desc):
                price=numeric(c.get(pricecol))
                if price is None or price<=0: raise ValueError(f'Brak prawidłowej ceny telefonu: {path.name}, wiersz {i}, {channel}')
                if (col==1 and any(numeric(c.get(k)) not in (None,ZERO) for k in (3,4,5))) or (col==8 and numeric(c.get(10)) not in (None,ZERO)):
                    raise ValueError('Telefon ma dodatkowe kwoty w wierszu; wymagana ręczna weryfikacja: '+desc)
                sales.append(Sale(day,name,desc,money(price),channel,path.name,i))
    if gross is None: raise ValueError('Brak wartości utargu całego dnia: '+path.name)
    report=Report(day,name,money(gross),sales,path.name); _=report.adjusted
    return report


def split_node(parent,node,repeat,index):
    count=int(node.getAttribute(repeat) or 1)
    if count==1: return node
    if index>0:
        before=node.cloneNode(True); before.setAttribute(repeat,str(index)); parent.insertBefore(before,node)
    if count-index-1>0:
        after=node.cloneNode(True); after.setAttribute(repeat,str(count-index-1)); parent.insertBefore(after,node.nextSibling) if node.nextSibling else parent.appendChild(after)
    node.removeAttribute(repeat)
    return node


def get_row(table,index):
    pos=1
    for row in kids(table,'table:table-row'):
        n=int(row.getAttribute('table:number-rows-repeated') or 1)
        if pos<=index<pos+n: return split_node(table,row,'table:number-rows-repeated',index-pos)
        pos+=n
    raise ValueError('Brak wiersza w szablonie.')


def get_cell(row,index):
    pos=1
    for node in row.childNodes:
        if node.nodeName not in ('table:table-cell','table:covered-table-cell'): continue
        n=int(node.getAttribute('table:number-columns-repeated') or 1)
        if pos<=index<pos+n:
            if node.nodeName!='table:table-cell': raise ValueError('Komórka jest scalona.')
            return split_node(row,node,'table:number-columns-repeated',index-pos)
        pos+=n
    while pos<=index:
        node=row.ownerDocument.createElement('table:table-cell'); row.appendChild(node); pos+=1
    return node


def put(c,value,formula=None):
    for attr in ('office:value','office:value-type','office:date-value','office:string-value','office:currency','table:formula','calcext:value-type'):
        if c.hasAttribute(attr): c.removeAttribute(attr)
    for p in kids(c,'text:p'): c.removeChild(p)
    d=c.ownerDocument; p=d.createElement('text:p'); c.appendChild(p)
    if isinstance(value,Decimal):
        c.setAttribute('office:value-type','float'); c.setAttribute('office:value',format(value,'f')); s=format(value,'f').replace('.',',')
    else:
        c.setAttribute('office:value-type','string'); s=str(value)
    if formula: c.setAttribute('table:formula',formula)
    p.appendChild(d.createTextNode(s))


def export(pay, reports, output, threshold):
    # Reload original to make repeat exports deterministic and preserve all other sheets.
    pay=payroll(pay.path); t=pay.table; d=pay.doc; rr=rows(t)
    if any(x.getAttribute('table:name')=='Telefactory' for x in sheets(d)) or label(cells(rr[41]).get(1)):
        raise ValueError('Szablon zawiera już rozliczenie lub zajęty wiersz 41. Wybierz oryginalny plik.')
    output=Path(output)
    if output.suffix.lower()!='.ods' or output.resolve()==pay.path.resolve(): raise ValueError('Zapisz nową kopię .ods, nie plik źródłowy.')
    unique=set(); imeis=set(); adjustments=[]; all_sales=[]; totals={p:ZERO for p in pay.people}; diffs={p:ZERO for p in pay.people}; bonusdiffs={p:ZERO for p in pay.people}
    for r in reports:
        if not r.sales: continue
        key=(r.day,r.name)
        if key in unique: raise ValueError('Powtórzone zestawienie pracownika i dnia: '+str(key))
        unique.add(key)
        if r.day not in pay.dates or r.name not in pay.people: raise ValueError('Nie znaleziono daty/pracownika w wypłatach.')
        i=pay.dates[r.day]; who,col,bonus,paycol=pay.people[r.name]; c=cells(rr[i]); person=label(c.get(who))
        if not re.match(re.escape(r.name)+r'(?:\s|$)',person,re.I): raise ValueError('Pracownik nie jest przypisany do dnia: '+r.source)
        prev=numeric(c.get(col)) or ZERO
        if prev not in (ZERO,r.gross,r.adjusted): raise ValueError(f'Utarg w wypłatach ({prev}) nie pasuje do raportu ({r.gross}) ani skorygowanego ({r.adjusted}): {r.source}')
        if c.get(col).hasAttribute('table:formula'): raise ValueError('Utarg zawiera formułę; nie nadpisuję jej.')
        # A blank payroll input is intentionally ineligible according to the supplied template.
        new = r.adjusted if prev!=ZERO and (threshold is None or r.adjusted>threshold) else ZERO
        old_bonus=numeric(c.get(bonus)) or ZERO
        new_bonus=new*Decimal('.03')
        diffs[r.name]+=new-prev; bonusdiffs[r.name]+=new_bonus-old_bonus
        adjustments.append((i,col,bonus,new,new_bonus,c.get(bonus).getAttribute('table:formula')))
        for s in r.sales:
            if s.imei and s.imei in imeis: raise ValueError('Powtórzony IMEI: '+s.imei)
            if s.imei: imeis.add(s.imei)
            if s.cost is None: raise ValueError('Uzupełnij wszystkie ceny zakupu.')
            totals[r.name]+=s.commission; all_sales.append(s)
    if not all_sales: raise ValueError('Brak telefonów Telefactory.')
    def cell(i,j): return get_cell(get_row(t,i),j)
    def adjust(i,j,delta,append=None):
        c=cell(i,j); f=c.getAttribute('table:formula'); n=numeric(c)
        if not f or n is None: raise ValueError('Brak oczekiwanej formuły w podsumowaniu.')
        put(c,n+delta,f+append if append else f)
    for i,col,bonus,new,new_bonus,f in adjustments:
        if not f: raise ValueError('Brak formuły premii w dniu.')
        if new: put(cell(i,col),new)
        elif numeric(cell(i,col)) is not None:
            c=cell(i,col); put(c,ZERO)
        put(cell(i,bonus),new_bonus,f)
    # Add a new detail sheet, retaining all original sheets and a summary immediately under payroll.
    detail=d.createElement('table:table'); detail.setAttribute('table:name','Telefactory'); t.parentNode.appendChild(detail)
    cols=d.createElement('table:table-column'); cols.setAttribute('table:number-columns-repeated','9'); detail.appendChild(cols)
    def add(values,formulas=None):
        row=d.createElement('table:table-row'); detail.appendChild(row)
        for j,value in enumerate(values):
            c=d.createElement('table:table-cell'); row.appendChild(c); put(c,value,(formulas or {}).get(j))
    add(['Data','Pracownik','Telefon / IMEI','Płatność','Sprzedaż (PLN)','Zakup (PLN)','Zysk (PLN)','Prowizja 10% (PLN)','Plik źródłowy'])
    refs={p:[] for p in pay.people}
    for i,s in enumerate(all_sales,2):
        add([s.day.strftime('%d.%m.%Y'),s.name,s.phone,s.payment,s.price,s.cost,s.price-s.cost,s.commission,s.source],{6:f'of:=[.E{i}]-[.F{i}]',7:f'of:=ROUND([.G{i}]*0.1;2)'})
        refs[s.name].append(f'[Telefactory.H{i}]')
    put(cell(41,1),'Prowizja Telefactory')
    combined=ZERO; bar_delta=ZERO
    for name,(who,col,bonus,paycol) in pay.people.items():
        adjust(35,col,diffs[name]); adjust(35,bonus,bonusdiffs[name]); refs_formula='of:='+'+'.join(refs[name]) if refs[name] else None
        put(cell(41,paycol),totals[name],refs_formula)
        delta=bonusdiffs[name]+totals[name]; combined+=delta
        letter='B' if paycol==2 else 'D'
        adjust(38,paycol,delta,f'+[.{letter}41]')
        if paycol==2: bar_delta=delta
    adjust(40,2,bar_delta); adjust(38,3,combined); adjust(38,9,sum(diffs.values(),ZERO))
    put(cell(41,3),sum(totals.values(),ZERO),'of:=[.B41]+[.D41]')
    # Write atomically, retaining styles, metadata and embedded files.
    fd,tmp=tempfile.mkstemp(suffix='.ods',dir=output.parent); os.close(fd)
    try:
        with ZipFile(pay.path) as zin, ZipFile(tmp,'w') as zout:
            for info in zin.infolist():
                zout.writestr(info,d.toxml(encoding='UTF-8') if info.filename=='content.xml' else zin.read(info.filename))
        os.replace(tmp,output)
    finally:
        if os.path.exists(tmp): os.unlink(tmp)
    return totals
