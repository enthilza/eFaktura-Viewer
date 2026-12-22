# eFaktura Viewer

Samostatný prezerač elektronických faktúr **Peppol BIS Billing 3.0** pre Windows 10 (2004+) / Windows 11 x64. C# / WPF, svetlá a tmavá téma v odtieňoch sivej. Predvolená je svetlá schéma; vlastný výber témy sa zapamätá. Dizajn podľa aplikácie Luma: Segoe UI Variable, zaoblené okná a ovládacie prvky, jemné obrysy a priehľadné pozadie s približne 95 % krytím. Papier faktúry zostáva nepriehľadný.

**[Stiahnuť eFakturaViewer.exe](https://github.com/enthilza/eFaktura-Viewer/releases/latest/download/eFakturaViewer.exe)** · [Vydania](https://github.com/enthilza/eFaktura-Viewer/releases)

## Použitie

Spustite EXE a pretiahnite XML do okna, použite Ctrl+O alebo odovzdajte cestu ako argument:

```bat
eFakturaViewer.exe "C:\Faktury\faktura.xml"
```

- Náhľad sa vždy generuje z XML. Pri prvom spustení sa prispôsobí výške; potom sa zachová posledná voľba výšky, šírky alebo ručného priblíženia aj pri prechode na ďalšiu faktúru a po reštarte. Prepínač **Vložené PDF** zobrazí prílohu; pri viacerých prílohách sa objaví výber konkrétneho PDF. Aktuálny zdroj je označený v záhlaví.
- Tlačidlo **Všetky vložené dokumenty** hneď za prepínačom **Vložené PDF** zobrazí zoznam všetkého, čo je vo faktúre priložené: PDF aj iné typy, napríklad TXT, XLS/XLSX alebo Word. Dvojklikom (alebo klávesom Enter či tlačidlom **Otvoriť**) sa dokument otvorí v aplikácii, ktorú má pre daný typ súboru nastavenú Windows. Otvára sa dočasná kópia iba na čítanie s označením pôvodu z internetu, takže Office ju zobrazí v chránenom zobrazení. Zdrojové XML sa nemení. Spustiteľné a systémové typy (napríklad EXE, BAT, JS, LNK) sa z bezpečnostných dôvodov neotvárajú. Staršie dočasné kópie sa odstránia pri ďalšom spustení.
- Tlačidlo **Podrobnejšie zobrazenie** v hornej lište prepne náhľad z XML na podrobné položky. Tabuľka sa začína stĺpcom GTIN a obsahuje aj číslo tovaru dodávateľa a cenu pred zľavou. Pod položkou sú v štyroch skupinách údaje o tovare, dodaní a objednávateľovi. Číslo objednávky zákazníka a číslo dodacieho listu majú samostatný rámček. Ďalšie vlastnosti FMCG, zľavy, popis a poznámky nasledujú pod nimi. Položky sú od seba oddelené medzerou. Prázdne polia sa nevypisujú a hodnoty sa neprepočítavajú. Predvolený zostáva jednoduchý náhľad; voľba platí pri listovaní medzi faktúrami a po reštarte sa začína znova jednoduchým náhľadom. Uloží a vytlačí sa to zobrazenie, ktoré je práve zapnuté; podrobný náhľad je označený v päte strany. Mimoriadne rozsiahlu faktúru (viac než 100 000 riadkov tabuľky vrátane doplnkových údajov alebo viac než 10 000 strán) podrobne zobraziť nemožno; aplikácia to oznámi a ponechá jednoduchý náhľad.
- Tlačidlo **Štruktúra XML** zobrazí rozbaľovací strom prvkov a atribútov súboru. Druhým kliknutím sa vrátite k náhľadu faktúry bez nového generovania.
- **Jedna obrysová vrstva** vedľa názvu aplikácie označuje základný BIS3. **Tri vrstvy s vyplnenou vrchnou plochou** označujú rozšírený BIS3 · FMCG. Po podržaní myši nad piktogramom uvidíte celý názov formátu. Vrstvy patria k pôvodnému XML aj pri zobrazení vloženého PDF. Aplikácia rozpoznáva FMCG podľa známych vlastností `AdditionalItemProperty`. Platnosť profilu formálne neoveruje.
- **Šípky vľavo/vpravo** prechádzajú XML v rovnakom priečinku, prirodzene zoradené podľa názvu. Na konci sa pokračuje od začiatku. Poradie možno obrátiť v ponuke.
- Spodný panel obsahuje navigačné šípky a údaje o súbore a stranách. Priblíženie sa ovláda lupou v záhlaví; spodné tlačidlá plus a mínus sa už neopakujú.
- Pri **jedinom XML** sa spodný panel skryje. Horné ovládanie prispôsobenia výške/šírke, témy, aktualizácie a príloh zostáva dostupné.
- **Koliesko** posúva strany, **Ctrl + koliesko** mení priblíženie. Horné tlačidlá **Prispôsobiť výške** a **Prispôsobiť šírke** prepnú spôsob zobrazenia.
- **Lupa v záhlaví** obsahuje mínus, posuvník, plus a aktuálne percentá. Umožňuje priblíženie od 10 do 500 % aj pri jedinej faktúre. Kliknutím na percentá sa vrátite na 100 %. Posuvník aj percentá sledujú prispôsobenie výške/šírke a zmenu veľkosti okna; ručne zvolená mierka sa zachová pri listovaní aj po reštarte. Pri XML strome je lupa neaktívna.
- **Šípky hore/dole** posúvajú zobrazenú faktúru. **Page Up / Page Down** posúvajú obsah o výšku náhľadu, aj keď má fokus tlačidlo v záhlaví. Na kraji dokumentu sa posun zastaví; medzi faktúrami naďalej prepínajú iba šípky vľavo/vpravo. Otvorená ponuka, výber prílohy a strom XML si zachovávajú vlastné ovládanie.
- Okno si pamätá posledný monitor, polohu, veľkosť a maximalizáciu. Pri odpojení monitora alebo zmene mierky Windows sa upraví do dostupnej pracovnej plochy. Minimalizácia pred zatvorením nezmení posledný viditeľný stav. Pri prvom spustení sa použije monitor pod kurzorom, pomer A4, najviac 97 % výšky obrazovky a spodný okraj 2 pixely nad panelom úloh. Okno možno presúvať za záhlavie a meniť jeho veľkosť ťahaním za ktorúkoľvek hranu alebo roh. Tlačidlo vedľa zavretia alebo dvojklik na záhlavie okno maximalizuje a vráti do pôvodnej veľkosti.
- Tlačidlo s otáznikom v záhlaví otvorí ponuku krátkych videonávodov na YouTube: zoznámenie s programom, hromadné premenovanie, triedenie a presun faktúr a aktualizácia mapovania EDITEL. Video sa otvorí v predvolenom prehliadači; program pritom neodosiela žiadne údaje o faktúrach.
- Texty rozhrania, dialógov, hlásenia a vlastné popisy v PDF používajú spisovnú slovenčinu s diakritikou. Obsah faktúr a neznáme označenia XML zostávajú pôvodné.
- **Ctrl+S** uloží zobrazené PDF, **Ctrl+P** otvorí tlač, **Esc** zavrie aplikáciu.
- Horné tlačidlá **Prepnúť schému** a **Aktualizovať aplikáciu** prepínajú tému a kontrolujú aktualizácie. Ďalšie funkcie sú pod ⋯ a v kontextovej ponuke. Vlastné oznamy, potvrdenia a priebeh aktualizácie používajú rovnaký zaoblený dizajn; systémový výber súboru a tlačiarne zabezpečuje Windows.
- Pri inom XML sa zobrazí **„Toto nie je eFaktúra.“** a rozbaľovací strom prvkov a atribútov. Šípky v aktívnom strome ovládajú strom; na ďalší súbor použite spodné tlačidlá alebo kontextovú ponuku.
- Pri poškodenom XML, DTD, neplatnej prílohe alebo nedostupnom súbore sa zobrazí chyba; ostatné súbory možno ďalej prezerať.

## Kontrola rozšíreného formátu podľa mapovania EDITEL

Od verzie **1.4.0** dokáže eFaktura Viewer priradiť doplnkové údaje z faktúr a dobropisov k poliam v mapovaní **INVOIC ↔ Peppol BIS Billing 3.0 SK FMCG**, ktoré [EDITEL zverejňuje na stránke technickej podpory](https://www.editelgroup.com/sk/infocentrum/technicka-podpora/#c19301). Kontrola prebieha v počítači používateľa. Faktúry sa EDITELu neposielajú.

1. Otvorte **⋯ → Aktualizovať mapovanie EDITEL…**. Aplikácia vyhľadá najnovší zošit na stránke EDITELu. Vlastný súbor XLSX môžete vybrať cez **Načítať zo súboru…**. Microsoft Excel nemusí byť nainštalovaný.
2. Porovnajte verzie a otvorte **Podrobnosti**. Zobrazia sa nové a odstránené vlastnosti, zmeny popisov, dátových typov a povinnosti polí. Aplikácia rozpozná aj zmenu podporovaných polí pri rovnakom čísle verzie.
3. Kliknite na **Použiť mapovanie**. Otvorený doklad sa znova skontroluje. Použitú verziu nájdete v **⋯ → Kontrola údajov…** pri rozšírenom doklade.

Každý používateľ Windows si spravuje mapovanie samostatne. Zabudovaná verzia 1.9 pozná 38 vlastností, verzia 1.11 ich pozná 42. Aktívna a predchádzajúca verzia sa ukladajú do `%LOCALAPPDATA%\eFakturaViewer\editel.json`. Na návrat vyberte **Obnoviť predošlé** a potvrďte ho. Pri výpadku siete alebo nekompatibilnom XLSX zostane pôvodné mapovanie v platnosti. Aktualizácia mapovania je nezávislá od aktualizácie aplikácie.

**Rozsah kontroly.** Aplikácia spája názov a hodnotu vlastnosti položky (BT-160 a BT-161) s definíciou v zošite. Pri rozpoznanom FMCG overuje povinnosť vlastností, číselné hodnoty a dátumy. Sleduje aj povinnosť podporovaných údajov v hlavičke (BT-16, BT-29, BT-46, BT-71 a BT-72). Osobitné pravidlá BIS3 a INVOIC zostávajú v platnosti. Napríklad GLN odberateľa môže byť v mapovaní voliteľný a pre spracovanie INVOIC povinný. Kontrola nepokrýva všetky pravidlá Peppol ani všetky obchodné dohody.

## Kontrola údajov

Po otvorení faktúry alebo dobropisu sa skontroluje celé XML vrátane položiek za poslednou stranou rýchleho náhľadu. **Červené „i“ pri názve aplikácie** otvorí zoznam upozornení. Stav kontroly je dostupný aj cez **⋯ → Kontrola údajov…**. Pri prepnutí na vložené PDF sa výsledok naďalej vzťahuje na XML.

**BIS3.** Aplikácia kontroluje prítomnosť povinných údajov a atribútov v [štruktúre faktúry](https://docs.peppol.eu/poacc/billing/3.0/syntax/ubl-invoice/tree/) aj [dobropisu](https://docs.peppol.eu/poacc/billing/3.0/syntax/ubl-creditnote/tree/). Ak je voliteľná skupina v XML uvedená, kontrolujú sa aj jej povinné polia. Medzi vybrané podmienené kontroly patrí referencia odberateľa alebo objednávky, identifikácia dodávateľa, rozpis DPH, účet pri úhrade prevodom a splatnosť alebo platobné podmienky pri kladnej sume faktúry. Pri základnom BIS3 sa osobitné dodacie údaje FMCG nevyžadujú.

**Dodacie údaje FMCG.** Podľa odporúčania SK FMCG 1.9 sú doplnkové vlastnosti voliteľné. [Pravidlo BR-54](https://docs.peppol.eu/poacc/billing/3.0/rules/ubl-tc434/BR-54/) vyžaduje názov aj hodnotu každej použitej vlastnosti. Pri rozpoznanom rozšírení aplikácia osobitne upozorní na tri údaje dôležité pri spracovaní tovaru.

| Údaj | Hlavička spoločná pre jednu dodávku | Vlastnosť položky pri zbernom doklade |
|---|---|---|
| Dátum dodania | `Delivery/ActualDeliveryDate` (BT-72) | `delivery_date` |
| GLN miesta dodania | `Delivery/DeliveryLocation/ID` so schémou `0088` (BT-71) | `delivery_party_gln` |
| Číslo dodacieho listu | `DespatchDocumentReference/ID` (BT-16) | `delivery_note_number` |

Pri jednej dodávke stačí príslušný údaj v hlavičke alebo pri každej položke. Rôzne čísla dodacích listov, dátumy dodania alebo GLN prevádzok v položkách sú znakom zberného dokladu. Rovnako sa posudzuje objednávka označená `Consolidated Invoice`. Vtedy sa kontrolujú všetky tri údaje pri každej položke. Dátum má v XML tvar `YYYY-MM-DD`. Pri GLN sa overí 13 číslic vrátane kontrolnej číslice. Čísla položiek v upozorneniach vyjadrujú poradie v XML od 1.

**GLN a spracovanie INVOIC.** Pri rozšírených faktúrach a dobropisoch sa kontrolujú aj údaje na automatické spracovanie tuzemských tovarových dokladov. Upozornenia sú v samostatnej časti, aby bolo jasné, ktoré požiadavky vyplývajú z tohto spôsobu spracovania.

- GLN odberateľa musí byť uvedený priamo v [BT-46](https://docs.peppol.eu/poacc/billing/3.0/syntax/ubl-invoice/cac-AccountingCustomerParty/cac-Party/cac-PartyIdentification/cbc-ID/) ako `AccountingCustomerParty/Party/PartyIdentification/ID` so schémou `0088`. Pre tento spôsob spracovania je odberateľ aj fakturačným miestom. Elektronická adresa odberateľa (BT-49, napríklad DIČ so schémou `0245`) ani GLN objednávateľa nenahrádzajú BT-46.
- GLN objednávateľa (centrály) sa kontroluje osobitne vo vlastnosti `ordered_by_gln`. GLN dodávateľa patrí do BT-29 so schémou `0088`. Chýbajúci GLN sám osebe neznamená, že doklad patrí inému odberateľovi.
- Ak chýba GLN predajne alebo skladu, na dohľadanie miesta dodania stačí platný BT-46 spolu s číslom príslušného dodacieho listu. Pri zbernej faktúre musí byť číslo na príslušnej položke. V detaile kontroly sa zobrazí poznámka. Aplikácia sama nevyhľadáva predajňu v externom systéme. Chybný GLN sa hlási aj vtedy, keď je dodací list k dispozícii.
- Pri zbernej faktúre sa kontroluje začiatok a koniec fakturačného obdobia. Ak v hlavičke chýbajú, stačia platné dátumy dodania na všetkých položkách. Dátum zdaniteľného plnenia sa kontroluje samostatne.
- Ďalšie kontroly zahŕňajú identifikačné a adresné údaje partnerov, splatnosť, spôsob úhrady, variabilný symbol, IBAN, BIC, odkazy na pôvodné doklady, EAN tovaru, typ položky, údaje o zľavách a zastúpenie sadzieb v rozpise DPH. Konštantný symbol sa nevyžaduje. Limit 25 000 položiek pre INVOIC je iba upozornením a nemení rozsah náhľadu.

**Odkazy na štruktúru INVOIC.** Pri upozorneniach rozšíreného dokladu, ktoré majú zodpovedajúce pole v štruktúre INVOIC, sa zobrazí označenie riadka a vysvetlenie povinnosti. Napríklad číslo dodacieho listu pri jednotkovej fakturácii patrí do hlavičky (HDR 18). Pri sumárnej fakturácii patrí ku každej položke (LIN 25).

V oficiálnom vydaní je pod vysvetlením výrez príslušného riadka PDF. Kliknite naň alebo na **Zväčšiť**. V detaile môžete tlačidlom **Kopírovať výrez** skopírovať pôvodný riadok ako obrázok. Tlačidlo **Kopírovať** v zozname upozornení skopíruje text vrátane odkazov a vysvetlení. Výrezy sú súčasťou EXE a fungujú bez internetu. Pri zostavení z verejných zdrojov bez obrazových podkladov sú dostupné textové odkazy a vysvetlenia.

Kontrola prebieha v počítači a nemení obsah XML. Nezahŕňa úplnú validáciu Peppol, kontrolu výpočtov ani podmienky závislé od obchodných dohôd či externých údajov. Upozornenia neblokujú prezeranie ani prácu so súbormi.

## Vzhľad generovanej faktúry

Generovaný náhľad používa prehľadné sivé bloky: výraznú sumu na úhradu a dátumy, dodávateľa a odberateľa vedľa seba, platobné údaje, jednoduchú tabuľku položiek a rozpis DPH. Podrobnejšie zobrazenie mení iba tabuľku položiek; hlavička dokladu, rozpis DPH a súčty sú rovnaké. Pri dobropise je suma označená ako suma dobropisu. Prázdne údaje sa nevypisujú; chýbajúca suma na úhradu je označená ako neuvedená.

Technické identifikátory Peppol, atribúty XML, opakované daňové kódy partnerov a zoznamy príloh náhľad nezapĺňajú. Úplný obsah zostáva v strome XML. Náhľad zachováva obchodné mená, adresy, IČO a daňové identifikátory, referenciu platby, poznámky a platobné podmienky. Sumy, preddavky, zľavy a zaokrúhlenie preberá z XML bez prepočítavania. Cena za viac kusov zostáva jasne označená, daň v inej mene má vlastné označenie a dlhé texty či veľa položiek pokračujú na ďalších stranách. Vložené PDF sa nemení.

## Triedenie faktúr do priečinkov

V ponuke **⋯ → Cieľové priečinky…** pridajte priečinky, pomenujte ich zrozumiteľne a nastavte ich poradie. Napríklad **Účtovníctvo**, **Na schválenie** a **Reklamácie**. Prvý priečinok je predvolený pre každú faktúru bez vlastného priradenia. Názov v aplikácii nemení názov priečinka na disku.

Tlačidlá **1 · Účtovníctvo**, **2 · Na schválenie** a ďalšie pokračujú v hornom riadku hneď za prepínačom **Vložené PDF**. Nemajú samostatný panel pod nástrojmi. Vybraný cieľ práve zobrazenej faktúry je zvýraznený. Úplnú cestu uvidíte po podržaní myši nad tlačidlom. Cieľ vyberiete kliknutím alebo klávesmi **1 až 9**; **0** označuje desiaty cieľ. Funguje aj numerická klávesnica. Pri úzkom okne sa tlačidlá prirodzene zalomia; pri veľkom počte cieľov sa dá horná lišta posúvať. Šípky vľavo/vpravo naďalej listujú faktúrami.

Priradenie zatiaľ nič nepresúva. Ciele, ich názvy, poradie a jednotlivé priradenia sa pamätajú aj po zatvorení aplikácie. Zmena poradia zachová konkrétny vybraný cieľ; nepriradené faktúry použijú nový prvý priečinok. Odstránenie cieľa z nastavení nemaže priečinok ani jeho súbory; jeho priradenia sa vrátia k predvoľbe.

**Presunúť faktúry** spracuje všetky rozpoznané XML faktúry a dobropisy priamo v otvorenom priečinku, aj tie, ktoré ste ešte neprezreli. Nepriradené dokumenty presunie do prvého cieľa. Každý XML sa presunie celý, vrátane vložených príloh, bez zmeny obsahu. Samostatné PDF, ostatné súbory, iné XML a podpriečinky zostávajú na mieste. Nové súbory doručené počas presunu počkajú na ďalšie triedenie.

Pri rovnakom názve sa nič neprepíše: použije sa voľný názov, napríklad `faktura (2).xml`. Cieľ zhodný so zdrojovým priečinkom sa odmietne. Zamknuté súbory, odkazy, súbory iba na čítanie, nečitateľné XML a dokumenty zmenené od priradenia zostanú na mieste s vysvetlením. Zmenený doklad treba znova otvoriť a priradiť. Medzi diskami sa najprv overí úplná kópia, až potom sa odstráni zdroj. Ak odstránenie zlyhá, hlásenie uvedie cestu k zachovanej kópii.

Po úspešnom presune sa náhľad vyprázdni. Pri chybe alebo prerušení sa zobrazí výsledok a zostávajúci dokument; už dokončené presuny sa automaticky nevracajú. Ak nenastavíte žiadne ciele, panel triedenia sa nezobrazí a aplikácia funguje ako bežný prezerač.

## Premenovanie faktúr

Horné tlačidlo **Premenuj** spracuje všetky rozpoznané XML faktúry a dobropisy priamo v otvorenom priečinku. Automatický názov úplne nahradí názvom podľa údajov XML:

`Dodávateľ_2026-11-27_2026-11-26_00123456_1.xml`

Za názvom dodávateľa nasledujú dátum vystavenia, dátum zdaniteľného plnenia, **variabilný symbol** a poradové číslo. V príklade je variabilný symbol `00123456` a poradové číslo `1`. Ak dátum zdaniteľného plnenia chýba, aplikácia použije `bez-datumu-ZP`.

Variabilný symbol sa číta z poľa `cac:PaymentMeans/cbc:PaymentID`. Aplikácia zachová úvodné nuly. Zo zápisu `/VS00123456/SS55/KS0308` použije iba `00123456`. Ak symbol chýba, nedá sa rozpoznať alebo sa v doklade uvádzajú rôzne variabilné symboly, na jeho mieste bude `bez-VS`.

Zakázané znaky v názve dodávateľa aplikácia nahradí pomlčkou a diakritiku zachová. Veľmi dlhý názov dodávateľa skráti na 120 znakov. Bez použiteľného názvu dodávateľa alebo platného dátumu vystavenia súbor ponechá a uvedie dôvod.

**Doplnenie VS do starších názvov.** Ak ste už faktúry premenovali staršou verziou, stlačte opäť **Premenuj**. Aplikácia vloží variabilný symbol pred pôvodné poradové číslo. Zachová názov dodávateľa a dátumy. Napríklad z `Dodávateľ_2026-11-27_2026-11-26_8.xml` vznikne `Dodávateľ_2026-11-27_2026-11-26_00123456_8.xml`. Ak sa symbol nedá určiť, doplní sa `bez-VS`. Ak sa neskôr v XML objaví jednoznačný symbol, nahradí toto označenie. Názvy s číselným VS zostanú nezmenené.

Súbory sa spracujú podľa času poslednej úpravy od najstaršieho. Pri rovnakom čase rozhodne pôvodný názov. Každý dodávateľ má samostatný číselný rad od 1. Dodávatelia s rovnakým názvom po očistení používajú spoločný rad. Nové faktúry pokračujú za najvyšším poradovým číslom daného dodávateľa v priečinku bez ohľadu na dátumy či variabilný symbol.

**Existujúci súbor sa neprepíše.** Premenovanie používa otvorený zdrojový súbor a systémový zákaz prepísania cieľa. Ak cieľ vznikne až počas operácie, aplikácia skúsi ďalšie poradové číslo. Obsah XML aj vložených príloh zostáva rovnaký. Ostatné súbory a podpriečinky sa nespracujú. Aktuálna faktúra zostane otvorená pod novým názvom a jej priradenie v profile používateľa sa zachová.

Na spoločnom sieťovom priečinku cez SMB sa celá dávka chráni výhradným otvorením súboru `.efaktura-premenuj.lock`. Rovnaký zámok používa aj presun faktúr. Rozhoduje otvorený súbor držaný serverom, **nie samotná existencia súboru**. Druhá inštancia zobrazí oznam; aktívny zámok nemaže. Pri zavretí alebo páde procesu sa zámok uvoľní. Po výpadku počítača či siete môže server potrebovať čas na zánik spojenia. Zostávajúci súbor bez aktívneho otvorenia nebráni ďalšej dávke. Strata spojenia s držaným zámkom zastaví pokračovanie. Toto vyžaduje spoločné úložisko rešpektujúce zámky SMB, nie nezávislé lokálne kópie synchronizované cez cloud.

## Zapamätané nastavenia

Poloha a veľkosť okna, maximalizácia, prispôsobenie výške/šírke, ručné priblíženie, farebná schéma, poradie súborov, posledný priečinok a kontrola aktualizácií sa ukladajú pre aktuálneho používateľa do `HKEY_CURRENT_USER\Software\eFakturaViewer`, do hodnoty `Settings`. Platia aj po premiestnení alebo aktualizácii EXE na tom istom počítači. Každý používateľ Windows má vlastné nastavenia.

Cieľové priečinky a priradenia faktúr sa ukladajú v tej istej vetve registra do samostatnej hodnoty `Workflows`. Obsahuje cesty, názvy a lokálne odtlačky obsahu na rozpoznanie zmenenej faktúry; samotné XML ani PDF sa do registra neukladajú. Tieto údaje sa nikam neodosielajú.

Nastavenia zo starších verzií v `%LOCALAPPDATA%\eFakturaViewer\settings.json` sa pri prvom uložení prevezmú do registra. Pôvodný súbor sa nemení; po prevzatí má register prednosť. Viac otvorených okien ukladá iba zmenené voľby, aby si navzájom neprepisovali ostatné nastavenia. Testy používajú samostatnú dočasnú vetvu registra.

## Otváranie dvojklikom

V kontextovej ponuke zvoľte **Otvárať XML v tejto aplikácii…**. Aplikácia sa zaregistruje do ponuky „Otvoriť v programe“ a otvorí priamo systémový výber predvolenej aplikácie pre **`.xml`**. Vyberte eFaktura Viewer a potvrďte voľbu; príponu už netreba vyhľadávať. Ak daný Windows priamy výber neposkytne, aplikácia zobrazí pokyny a otvorí všeobecné nastavenia predvolených aplikácií. Alternatívne použite pravé tlačidlo na XML → Otvoriť v programe → Vybrať inú aplikáciu.

Výber predvolenej aplikácie potvrdí používateľ. Program neobchádza Windows UserChoice. Priradenie aplikácie sa vzťahuje na všetky XML; dokumenty, ktoré nie sú faktúrami, sa zobrazia ako strom. Po premiestnení EXE registráciu zopakujte.

## Samostatný EXE a zostavenie

Na cieľovom PC netreba inštalovať .NET, Python, prehliadač ani aplikáciu na PDF. PDF zobrazuje komponent Windows. Niektoré vnútorné knižnice sa pri štarte automaticky rozbalia do systémovej vyrovnávacej pamäte .NET.

Na zostavenie treba Windows x64, .NET 10 SDK a pri prvom zostavení internet na obnovenie balíkov NuGet:

```bat
build.cmd -NoPause -Verify
```

Vznikne `eFakturaViewer.exe` priamo v koreňovom priečinku projektu. Dočasné súbory vznikajú v `C:\Temp\eFakturaViewer\build` a po zostavení sa odstránia. Protokol a syntetické overovacie dokumenty pri `-Verify` zostávajú v `C:\Temp\eFakturaViewer\test-results`. Staré priečinky zostavenia v projekte sa upracú; zdroje, `.secrets` a spoločná vyrovnávacia pamäť NuGet zostávajú zachované. Odkazy a asociácie smerujúce na pôvodné `dist\eFakturaViewer.exe` treba nasmerovať na nový EXE v koreni projektu.

Vlastný test používa samostatný dočasný profil a izolovanú vetvu registra; nemení nastavenia ani uloženú schému používateľa.

## Aktualizácie a vydávanie

Pri štarte prebehne automatická kontrola novej verzie; možno ju vypnúť v ponuke. Ak sa nájde novšia verzia, automaticky sa zobrazí ponuka s tlačidlom **Aktualizovať**. Sťahovanie a inštalácia sa spustia až po potvrdení. Po odmietnutí zostáva dostupná ručná aktualizácia; ponuka sa pri listovaní neopakuje. Ak je otvorený iný dialóg alebo prebieha presun faktúr, ponuka počká na jeho ukončenie. Bez novej verzie alebo pri nedostupnej sieti sa pri štarte nezobrazuje oznam a prezeranie pokračuje.

Kontrola na pozadí má limit 15 sekúnd. Ručná kontrola ju zruší a zobrazí vlastný priebeh. Bodka pri hornom tlačidle aktualizácie a jeho popis oznamujú dostupnú verziu aj po prepnutí faktúry.

Pri dočasnom výpadku spojenia alebo chybe HTTP 408, 500, 502, 503 či 504 sa pre každý sťahovaný súbor vykonajú najviac tri pokusy, s prestávkami 1 a 2 sekundy. Prerušený súbor sa sťahuje od začiatku; po dokončení sa vždy overí jeho veľkosť, podpis a verzia. Opakovanie možno zrušiť. Ak problém pretrvá, zobrazí sa slovenské vysvetlenie. Ponuka novej verzie ešte nezaručuje, že server vzápätí zvládne aj sťahovanie celého EXE. Po odstránení ponúknutého vydania ďalší pokus znova vyhľadá aktuálnu verziu.

Vydania obsahujú EXE, podpísaný `update.json` a `update.sig`. Overuje sa podpis RSA/SHA-256 manifestu aj EXE; **samostatný kontrolný súčet ani odtlačok EXE sa nezverejňuje**. Verejný overovací kľúč je zabudovaný v aplikácii a je súčasťou zdrojového kódu. Podpis aktualizácie nie je podpisom Authenticode súboru Windows EXE.

Samotný GitHub však od 03.06.2025 automaticky vytvára a zobrazuje nemenný odtlačok SHA-256 každého súboru vydania. Túto vlastnosť platformy naša aplikácia neriadi. Nie je to súkromný kľúč ani podpisovacie tajomstvo. [Oznam GitHubu](https://github.blog/changelog/2025-06-03-releases-now-expose-digests-for-release-assets/)

Aktualizátor počká na ukončenie okna, vymení EXE, overí štart a otvorí pôvodný XML. Pri zlyhaní kontroly štartu obnoví zálohu. Umiestnenie EXE musí povoľovať zápis. Súbory aktualizácie a prípadný záznam chyby sú v `%LOCALAPPDATA%\eFakturaViewer`.

Obnova zálohy pri krátkodobom zámku súboru počká najviac jednu sekundu. Chyby podpisu, veľkosti balíka alebo zápisu na disk sa neopakujú ako dočasné sieťové chyby.

Pre vydavateľa:

1. Zvýšiť `Version` v `src/eFakturaViewer/eFakturaViewer.csproj` a pripraviť `release-notes.md`.
2. Spustiť `build.cmd -NoPause -Verify` a skontrolovať výsledok vrátane preskočených kontrol.
3. Spustiť `powershell -NoProfile -File scripts\prepare-release.ps1`.
4. Overiť balík: `eFakturaViewer.exe --verify-package "C:\Temp\eFakturaViewer\release"` (kód 0 = úspech).
5. Uložiť zmeny do commitu a odoslať zdroje na GitHub, potom spustiť `scripts\publish-release.ps1`.

Podpisovanie pripraví balík v `C:\Temp\eFakturaViewer\release`; po úspešnom publikovaní sa tento dočasný balík odstráni. Podpisovanie aj klient overujú zhodu verzie EXE s manifestom. Publikačný skript stiahne nové vydanie, overí podpis aj štart a až potom odstráni staršie vydania s ich prílohami. Na GitHube zostáva najnovšie vydanie; história zdrojov a značky verzií sa nemažú.

Súkromný podpisovací kľúč je **v priečinku projektu** v `.secrets/signing-key.xml`. Synchronizuje sa spolu s projektom cez Nextcloud a jeho prenosný formát RSA XML nie je viazaný na počítač ani účet Windows. Celý priečinok `.secrets` je vylúčený z Gitu; kľúč sa nepribaľuje k EXE ani k vydaniu. Pri bežnom vydaní ho nemeňte: nainštalované aplikácie dôverujú pôvodnému verejnému kľúču. `-InitializeKey` slúži len na prvé založenie identity vydavateľa. Na ďalšom počítači stačí synchronizovaný projekt, nástroje na zostavenie a prihlásenie do GitHub CLI cez `gh auth login`; podpisovací kľúč sa používa priamo z projektu.

## Rozsah a ochrana dokumentov

Podporované sú Invoice a CreditNote, položky, základné množstvo ceny, DPH, zľavy/prirážky a platby. Profil FMCG sa rozpoznáva podľa vlastností položiek v aktívnom mapovaní. Položky tvoria jednu súvislú tabuľku základných údajov. Technické doplnky a údaje FMCG sa pod položkami nevypisujú. Všetky údaje vrátane neznámych vlastností zostávajú v strome XML. PDF nepotvrdzuje platnosť BIS ani zhodu s vloženou prílohou.

Pri prezeraní sa vstupné súbory iba čítajú. Premenovanie sa vykoná iba po stlačení **Premenuj**. Presun rozpoznaných XML sa vykoná iba po stlačení **Presunúť faktúry** do používateľom nastavených priečinkov. Obsah sa nemení. Nie je tu evidencia, import do databázy ani úhrady. PDF sa vytvára v pamäti. Dokumenty sa neodosielajú na žiadnu externú službu. Cieľ presunu môže byť aj používateľom zvolený sieťový priečinok. Internet sa používa na aktualizácie aplikácie z GitHubu a na vyžiadanie mapovania zo stránky EDITELu. Parser XML zakazuje DTD a externé entity. Externé prílohy sa automaticky nesťahujú.

Faktúra s viac než 500 položkami sa otvorí rýchlym náhľadom prvých 5 strán. Celá faktúra sa pripraví až pri posune za piatu stranu; dovtedy je na ďalšej strane koliesko **Načítavam celú faktúru…** a počítadlo strán ukazuje „5+“. Uloženie PDF a tlač vždy počkajú na celý dokument. V rýchlom náhľade päta strany neuvádza celkový počet strán.

Prevádzkové limity: XML 256 MB, 100 000 položiek, náhľad PDF 10 000 strán. Zberné faktúry s desaťtisícmi položiek sa otvoria, ale náhľad sa pripravuje dlhšie a potrebuje viac pamäte: pri 50 000 položkách FMCG približne 20 sekúnd a 2 až 3 GB, pri 100 000 položkách približne dvojnásobok. Hlavička tabuľky položiek sa pri veľmi dlhých faktúrach po každých 500 položkách zopakuje aj uprostred strany. PDF nad limitom sa dá uložiť celé a údaje prezrieť v strome XML. Pri prílohe chránenej heslom alebo nečitateľnej prílohe sa zobrazí chyba; prepínačom sa dá vrátiť ku generovanému náhľadu. Tlač pripravuje jednotlivé strany na požiadanie; aplikácia neuchováva bitmapy celého dokumentu naraz. Limity nie sú limitmi štandardu BIS.

## Overenie

Regresné kontroly sú v `SelfTest.cs`, `ReviewTests.cs` a `AttachmentTests.cs`. Overujú základný BIS, FMCG, dobropis, nezmenené vstupy, prefixy menných priestorov XML, DTD/XXE vrátane UTF-16, poškodené XML/PDF/base64, viac príloh, presnosť cien a dátumov, 2 000 a 6 000 položiek, limit 100 000 položiek, prílohy iných typov než PDF, dlhý text, podpisy a rýchle listovanie počas vykresľovania. Ďalej overujú obnovu po chybe aktualizácie, ukončenie zamrznutej sondy, zamknutú zálohu, upratovanie, izoláciu nastavení, rozmery a úchopy okna, obe témy, modálne okná a horné nástroje pri jedinom XML. Aktuálny výsledok je v `C:\Temp\eFakturaViewer\test-results\self-test.json`.

V odpojenej relácii Windows nemusí WPF vykresliť ani nezávislú grafickú sondu. Vizuálne kontroly okna sú vtedy označené ako **preskočené**, nie úspešné. PDF je možné vykresliť a overiť nezávisle. Ručné overenie fyzickej tlačiarne, monitorov s rôznym DPI a výpadkov konkrétneho sieťového disku zostáva na cieľovom PC.

`WorkflowTests.cs` používa výlučne pracovné kópie syntetických faktúr a izolovanú vetvu registra. Overuje priradenia, kolízie názvov, zachovanie iných súborov, zmenený a zamknutý zdroj, prerušenie dávky, kopírovanie s overením obsahu, číselné klávesy, pomenované tlačidlá a vyprázdnenie náhľadu po presune.

`UpdateTransportTests.cs` bez prístupu na internet simuluje dočasné chyby HTTP, prerušenie tela odpovede, neúplný súbor, zrušenie počas čakania a trvalé chyby. Overuje obmedzený počet pokusov, obnovenie sťahovania od začiatku a zachovanie kontrol veľkosti.

## Zdrojový kód

`src/eFakturaViewer`: parser XML, tvorba PDF, prezerač WPF, aktualizátor a integrované kontroly. `scripts`: zostavenie, ikona, podpisovanie a publikovanie. `examples`: iba syntetické doklady.

Súkromné testovacie faktúry, pôvodné zdroje cudzieho projektu a originálna dodávateľská špecifikácia sa nepublikujú. Verejný repozitár obsahuje celý zdrojový kód tejto aplikácie. Licencie závislostí: [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

`RenameTests.cs` overuje číslovanie, opakované spustenie, nezmenený obsah, zachovanie priradenia, kolíziu vzniknutú počas operácie a výhradný zámok medzi nezávislými procesmi vrátane násilného ukončenia testovacieho procesu. Konkrétny vzdialený SMB server a odpojenie siete sa overujú v cieľovom prostredí.
