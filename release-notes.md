# eFaktura Viewer 1.5.0

## Podrobnejšie zobrazenie položiek

V hornej lište pribudlo tlačidlo **Podrobnejšie zobrazenie**. Prepne náhľad z XML na podrobné položky:

- v riadku položky pribudne **poradové číslo, GTIN, číslo tovaru dodávateľa a cena pred zľavou**,
- pod položkou sa vypíšu všetky ďalšie údaje, ktoré v XML naozaj má: číslo tovaru odberateľa, krajina pôvodu, vlastnosti FMCG (napríklad miesto dodania, objednávateľ, číslo objednávky a dodacieho listu), zľavy, popis a poznámky.

Vlastnosti FMCG majú slovenské popisy podľa aktívneho mapovania EDITEL; neznáma vlastnosť sa zobrazí pod pôvodným názvom. Prázdne polia sa nevypisujú a hodnoty sa neprepočítavajú.

Predvolený zostáva jednoduchý náhľad. Voľba platí pri listovaní medzi faktúrami, po reštarte sa začína znova jednoduchým náhľadom. Uloží a vytlačí sa to zobrazenie, ktoré je práve zapnuté; podrobný náhľad je označený v päte strany. Vložené PDF sa nemení.

Mimoriadne rozsiahlu faktúru (viac než 100 000 riadkov tabuľky vrátane doplnkových údajov alebo viac než 10 000 strán) podrobne zobraziť nemožno. Aplikácia to oznámi a ponechá jednoduchý náhľad.

## Tlačidlo Štruktúra XML

Strom prvkov a atribútov súboru bol doteraz dostupný iba cez ponuku. Nové tlačidlo **Štruktúra XML** ho zobrazí jedným kliknutím a druhým kliknutím vráti náhľad faktúry.

Rozsah kontroly rozšíreného formátu **Peppol BIS Billing 3.0 SK FMCG** podľa mapovania, ktoré [EDITEL zverejňuje na stránke technickej podpory](https://www.editelgroup.com/sk/infocentrum/technicka-podpora/#c19301), sa nemení. Faktúry zostávajú vo vašom počítači a výsledok nenahrádza úplné overenie súladu s pravidlami Peppol.
