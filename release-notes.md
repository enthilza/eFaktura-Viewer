# eFaktura Viewer 1.4.1

## Oprava kontroly recyklačného a autorského poplatku

Zabudované mapovanie EDITEL 1.9 prevzalo zo zošita vymenené typy štyroch polí. Typ poplatku očakávalo ako číslo a poplatok na jednotku ako text. Správna faktúra s textovým kódom typu poplatku preto dostala upozornenie **Nesprávny formát**.

- **Typ recyklačného poplatku** a **Typ autorského poplatku** sa teraz kontrolujú ako text.
- **Recyklačný poplatok na jednotku** a **Autorský poplatok na jednotku** sa teraz kontrolujú ako číslo.

Zabudované mapovanie sa v týchto štyroch poliach zhoduje so zošitom EDITEL 1.11. Kto si mapovanie v ponuke **⋯ → Aktualizovať mapovanie EDITEL…** už aktualizoval, mal kontrolu správnu aj doteraz.

Rozsah kontroly rozšíreného formátu **Peppol BIS Billing 3.0 SK FMCG** podľa mapovania, ktoré [EDITEL zverejňuje na stránke technickej podpory](https://www.editelgroup.com/sk/infocentrum/technicka-podpora/#c19301), sa nemení. Faktúry zostávajú vo vašom počítači a výsledok nenahrádza úplné overenie súladu s pravidlami Peppol.
