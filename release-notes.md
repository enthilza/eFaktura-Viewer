# eFaktura Viewer 1.3.8

Oprava rozpoznania faktúr, ktoré aplikácia nesprávne označila hlásením „Toto nie je eFaktúra.“

- Faktúra sa rozpozná aj vtedy, keď je v XML pred identifikátorom špecifikácie alebo za ním medzera, tabulátor či nový riadok.
- Takéto faktúry už spracujú aj tlačidlá **Premenuj** a **Presunúť faktúry**, ktoré ich doteraz vynechávali.
- Obsah XML sa nemení. Doklady s iným identifikátorom sa naďalej zobrazia iba ako strom XML.
