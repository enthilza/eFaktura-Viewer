# eFaktura Viewer 1.3.6

Pri otvorení faktúry alebo dobropisu sa skontrolujú povinné údaje BIS3. Ak niektoré chýbajú, vedľa názvu aplikácie sa zobrazí **červené „i“**.

- Kliknutím zobrazíte upozornenia s cestou v XML a číslami dotknutých položiek. Celý zoznam môžete skopírovať.
- Pri rozšírených dokladoch FMCG sa osobitne kontroluje dátum dodania, GLN prevádzky a číslo dodacieho listu. Pri zberných dokladoch sa kontroluje každá položka.
- GLN odberateľa (BT-46) sa vyžaduje aj vtedy, keď je uvedené DIČ alebo GLN objednávateľa. Aplikácia rozlišuje chýbajúci a neplatný GLN.
- Samostatná časť uvádza upozornenia pre spracovanie INVOIC vrátane údajov o partneroch, platbe, položkách a rozpise DPH. Pri zbernej faktúre možno obdobie určiť aj z dátumov dodania na všetkých položkách.
- Výsledok nájdete aj cez **⋯ → Kontrola údajov…**. Vzťahuje sa na celé XML aj pri rýchlom náhľade alebo zobrazení vloženého PDF.

Kontrola prebieha v počítači a nemení doklady. Ide o kontrolu vybraných údajov, ktorá nenahrádza úplnú validáciu Peppol.
