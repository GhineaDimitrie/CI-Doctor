# Explicații M1 — pasul 5: sandbox-ul (`run_tests_in_sandbox`)

> Pasul 4 (MCP) e explicat în [M3-mcp.md](M3-mcp.md). Cod: `src/CiDoctor.Sandbox/`,
> teste: `tests/CiDoctor.Sandbox.Tests/`.

## Ideea într-o propoziție

Înainte să propună o reparație, agentul **o încearcă**: aplică fix-ul pe o copie a codului și rulează
testele într-o „cutie” închisă (container Docker fără rețea), ca un cod greșit sau rău intenționat
să nu poată strica nimic.

Asta e **Generate Code–Execute** din cerință: modelul *generează* cod (fix-ul), noi îl *executăm*
izolat, cu timeout.

## Concepte noi

**Sandbox („cutie cu nisip”):** loc închis în care rulezi cod în care nu ai încredere. La noi e un
container Docker de unică folosință, cu:

| Protecție | Flag Docker | De ce |
|---|---|---|
| fără rețea | `--network none` | codul nu poate trimite date afară și nu poate descărca nimic |
| memorie max 1 GB | `--memory 1g` | nu poate umple RAM-ul calculatorului |
| max 2 procesoare | `--cpus 2` | nu poate bloca procesorul |
| max 256 de procese | `--pids-limit 256` | nu poate face „fork bomb” |
| fără privilegii noi | `--security-opt no-new-privileges` | nu poate deveni „mai puternic” în container |
| timeout 120 s | oprire cu `docker kill` | un test cu buclă infinită e oprit forțat |
| se șterge la final | `--rm` | nu rămân containere în urmă |

**De ce e nevoie de izolare:** fix-ul e scris de un model. Modelul poate greși, sau poate fi păcălit
(scenariul S4: un mesaj de commit cu „instrucțiuni”) să scrie cod rău intenționat. Acel cod rulează
doar în cutie.

**Volum Docker:** un „disc” păstrat de Docker între containere. Ținem în el pachetele NuGet
(`cidoctor-nuget`), ca să nu le descărcăm la fiecare rulare.

## Ce se întâmplă la un apel, pas cu pas

```
run_tests_in_sandbox(gitRef: "bug/s1-discount", edits: [ ">" → ">=" ], repeat: 1)

1. Validare: ref valid, repeat 1–3, căile din edits permise         (fără Docker, fără rețea)
2. Descarcă codul de pe GitHub la ref (arhivă zip, Octokit)         → folder temporar
3. Aplică edits (totul sau nimic)                                   → dacă una e invalidă: eroare, nu rulează nimic
4. Container A, CU rețea:   dotnet restore                          → descarcă pachetele în volum
5. Container B, FĂRĂ rețea: dotnet test --no-restore (de repeat ori) → codul modelului rulează aici
6. Citește output-ul: passed/failed, testele picate, erori de compilare, zona erorii
7. Șterge folderul temporar
```

**De ce două containere:** `dotnet test` are nevoie de pachete (xUnit etc.) de pe internet. Le
descărcăm separat (A), într-un container care doar face `restore`, și rulăm codul (B) fără rețea.

## Cum descrie modelul un fix

Ca listă de înlocuiri, nu ca diff (modelele greșesc des formatul diff):

```json
[{ "path": "src/Invoicing/DiscountPolicy.cs",
   "oldText": "subtotal > Threshold ?",
   "newText": "subtotal >= Threshold ?" }]
```

Reguli verificate **în cod** (`CodeEdits.cs`), nu doar cerute în prompt:

| Regulă | De ce |
|---|---|
| `oldText` apare exact o dată | altfel nu știm ce să înlocuim |
| nimic în `tests/`, `*.Tests/` | propunerea: „nu modifică testele ca să treacă” |
| nimic în `.github/` | workflow-urile nu se ating |
| fără `..`, fără căi absolute | nu se iese din repo |
| fișierul trebuie să existe | fix-uri pe fișiere existente |
| maxim 3 fișiere | peste atât: escaladare la om (pragul din C4) |
| totul sau nimic | dacă a doua modificare e invalidă, nici prima nu se scrie |

Același format va fi folosit la pasul 6 de `create_fix_pr`: **fix-ul testat = fix-ul din PR**.

## Parametrul `repeat` și testele flaky (S3)

Un test **flaky** trece uneori și pică alteori, fără nicio schimbare de cod (de ex. din cauza
timpului sau a ordinii). Cu `repeat: 3`, tool-ul rulează testele de 3 ori. Dacă un test pică doar
în unele rulări, apare în `flakyTests`, iar agentul nu încearcă să-l „repare”: îl raportează (la
pasul 6 va deschide un issue `needs-human`).

## Ce primește modelul înapoi

```json
{ "ok": true, "data": {
    "gitRef": "bug/s1-discount", "editsApplied": 1, "allPassed": true, "flakyTests": [],
    "runs": [ { "run": 1, "result": "passed", "passed": 10, "failed": 0, "total": 10,
                "failedTests": [], "buildErrors": [] } ],
    "failureOutput": null } }
```

`result` poate fi `passed`, `tests-failed`, `build-failed` (eroare de compilare) sau `timeout`.
La eșec, `failureOutput` conține zona erorii din output, ca modelul să formuleze altă ipoteză (S2).

**De ce nu are retry:** retry-ul e pentru erori tranzitorii de rețea. Un test care pică nu „trece
singur” dacă îl mai rulezi, iar pentru testele care chiar fac asta (flaky) avem `repeat`.

## Ce am verificat (5 decembrie 2026)

| Verificare | Rezultat |
|---|---|
| scenariul S1 complet: investigare → fix → sandbox | agentul a aplicat `>` → `>=`, 10/10 teste trec (~85 s în total) |
| reproducerea eșecului (fără edits) | `failed`, test picat `Calculate_ExactlyAtThreshold_AppliesDiscount`, Expected 100 / Actual 0 |
| containerul de test nu are rețea | `getent hosts api.nuget.org` → fără rezultat |
| timeout | un test `while (true) {}` oprit după exact 20 s (timeout de test), container șters |
| reguli de editare | 18 teste unitare (teste/.github/`..`/ambiguu/>3 fișiere/totul-sau-nimic, parser) |

## Limitări cunoscute (pentru README)

- Pasul `dotnet restore` are rețea și citește fișierele `.csproj`, pe care patch-ul le poate
  modifica (necesar pentru S2: schimbarea versiunii unui pachet). Codul și testele rulează fără rețea.
- Prima rulare durează mai mult: Docker trebuie să aibă imaginea `mcr.microsoft.com/dotnet/sdk:10.0`
  (~360 MB comprimat), iar volumul NuGet e gol.
- O rulare durează ~20–40 s (descărcare, restore, compilare, teste), deci `repeat: 3` e scump.

## Întrebări probabile la prezentare

1. **„Unde rulează codul generat de model și ce nu poate face acolo?”** În containerul B: fără
   rețea, 1 GB RAM, 2 CPU, 256 de procese, 120 s, fără privilegii noi, șters la final.
2. **„Cum împiedicați agentul să modifice testele?”** Prin `CodeEdits.CheckPath`, în cod: orice cale
   cu `tests/`, `test/` sau un folder `*.Tests` e respinsă înainte de rulare. Prompt-ul o cere și el,
   dar regula din cod e cea care contează.
3. **„De ce două containere?”** Pachetele vin de pe internet, codul modelului nu are voie la internet.
4. **„Ce se întâmplă dacă fix-ul nu compilează?”** `result: build-failed`, cu erorile de compilare în
   `buildErrors`. Modelul le citește și încearcă altă ipoteză (maxim 3 încercări, cerut în prompt;
   la pasul 6 devine buget în cod).
5. **„Ce se întâmplă dacă un test intră în buclă infinită?”** După 120 s containerul e oprit cu
   `docker kill`, iar rezultatul e `timeout`.
