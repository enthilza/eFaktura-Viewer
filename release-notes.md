# eFaktura Viewer 1.3.3

Aplikáciu sme znova zostavili a podpísali na distribúciu cez automatickú aktualizáciu. Funkcie zostávajú rovnaké ako vo verzii 1.3.2.

Tlačidlo **Premenuj** pridá do názvu súboru variabilný symbol faktúry pred poradové číslo.

V názve `Dodávateľ_2026-12-14_2026-12-13_00123456_7.xml` je variabilný symbol `00123456` a poradové číslo `7`.

- Úvodné nuly variabilného symbolu zostanú zachované.
- Ak variabilný symbol chýba alebo sa nedá jednoznačne určiť, v názve sa zobrazí `bez-VS`.
- Staršie názvy zostanú bez zmeny. Číslovanie každého dodávateľa pokračuje za jeho najvyšším poradovým číslom v priečinku.
