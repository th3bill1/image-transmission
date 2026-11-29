# Raporty

Dokumenty kompiluje się LuaLaTeX-em (polskie dzielenie wyrazów, kroje OpenType):

```bash
cd docs/reports/km1
latexmk -lualatex km1-report.tex
```

Raport KM1 składa się z trzech plików:

- `km1-report.tex` — wygląd (KOMA-Script `scrartcl`, Source Serif 4 / Source Sans 3), strona tytułowa,
- `km1-wspolne.tex` — kolory, style rysunków TikZ, listingi, tytuł i streszczenie,
- `km1-tresc.tex` — treść raportu (rozdziały, rysunki, tabele, bibliografia).

Pakiety potrzebne w minimalnej instalacji TeX Live / TinyTeX:

```bash
tlmgr install babel-polish hyphen-polish polski fontspec unicode-math luatexbase \
  koma-script sourceserif sourcesans sourcecodepro libertinus-fonts libertinus-otf \
  fontawesome5 pgfplots adjustbox collectbox mathtools booktabs listings microtype enumitem
```
