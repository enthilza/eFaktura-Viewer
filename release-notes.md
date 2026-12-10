# eFaktura Viewer 1.3.0

Zberné faktúry s desaťtisícmi položiek a otváranie príloh iných typov než PDF.

- Limit položiek sa zvýšil z 2 000 na 100 000, limit veľkosti XML z 30 MB na 256 MB a náhľad zobrazí až 10 000 strán.
- Generovanie náhľadu veľkých faktúr je výrazne rýchlejšie: 50 000 položiek približne 14 sekúnd namiesto 105. Pri veľmi dlhých faktúrach sa hlavička tabuľky po každých 500 položkách zopakuje aj uprostred strany.
- Veľká faktúra potrebuje viac pamäte, pri 50 000 položkách približne 2 až 3 GB.
- Nové tlačidlo **Prílohy** vypíše vložené súbory iných typov než PDF (TXT, XLS/XLSX, Word a ďalšie). Kliknutím sa príloha otvorí v aplikácii, ktorú má pre daný typ nastavenú Windows.
- Príloha sa otvára ako dočasná kopia iba na čítanie s označením pôvodu z internetu. Spustiteľné a systémové typy súborov sa neotvárajú. Zdrojové XML sa nemení.
