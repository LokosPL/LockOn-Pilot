import unittest
from decimal import Decimal
from datetime import date
from telefactory import Sale, Report, MARK, money

class TestCommission(unittest.TestCase):
    def sale(self, price='549', cost='459'):
        return Sale(date(2026,1,1),'Test','Telefon TELEFAKTORY',Decimal(price),'Karta','test.ods',3,Decimal(cost) if cost is not None else None)
    def test_commission(self):
        s=self.sale(); self.assertEqual(s.commission,Decimal('9.00'))
        r=Report(s.day,s.name,Decimal('5347.50'),[s],'test.ods'); self.assertEqual(r.adjusted,Decimal('4798.50'))
    def test_rounding(self):self.assertEqual(self.sale('10.05','10').commission,Decimal('0.01'))
    def test_missing_and_loss(self):
        for s in [self.sale(cost=None),self.sale('1','2')]:
            with self.assertRaises(ValueError):_ = s.commission
    def test_marker(self):
        for s in ['telefon tElEfAkToRy','TELEFACTORY','(Telefaktory)']:self.assertTrue(MARK.search(s))
        self.assertFalse(MARK.search('nieTELEFAKTORYTest'))
    def test_input(self):
        self.assertEqual(money('459,00'),Decimal('459.00'))
        for s in ['-1','1.001','NaN','Infinity']:
            with self.assertRaises(ValueError):money(s)

if __name__=='__main__':unittest.main()
