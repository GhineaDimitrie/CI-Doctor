# Pasul 6 — PR, issue, bugetul de pași (C2)

Autor: M1 (Dimi). Explicație pe înțelesul oricui din echipă.

## Ce face, pe scurt

Până la pasul 5 agentul doar *citea* și *verifica*. Acum are două tools **cu efect**:

| Tool | Ce face | Când îl folosește |
|---|---|---|
| `create_fix_pr` | creează branch `ci-doctor/fix-...`, pune fix-ul pe el, deschide un Pull Request spre branch-ul picat | fix-ul a trecut testele în sandbox |
| `create_issue` | deschide un issue cu etichetele `needs-human` + `ci-doctor` | flaky, cauză negăsită, 3 fix-uri eșuate, buget epuizat |

Plus o **limită de pași** (bugetul), ca agentul să nu se învârtă la infinit.

Analogie: agentul e un mecanic. La pasul 5 avea voie să deschidă capota și să încerce piesa pe un stand
de probă. Acum poate și să **lase mașina reparată la recepție** (PR) sau să **scrie un bilet pentru șef**
(issue). Dar are un **număr fix de minute** pe mașină (bugetul); când se termină, scrie biletul și se oprește.

## Cum funcționează

### 1. Pattern-ul de reasoning (C2): ReAct
Modelul gândește → cere un tool → vede rezultatul → gândește din nou. Bucla asta o face **MAF** singur
(invocarea automată de funcții). Noi **nu** am scris o buclă proprie — cerința o interzice dacă invocarea
automată e pornită.

### 2. Bugetul (`StepBudget.cs`)
- maxim **12 apeluri de tool** și maxim **3 încercări de fix** (= `run_tests_in_sandbox` cu `edits`) pe sarcină;
- fiecare tool e „învelit” în `BudgetedFunction`: înainte de apel, bugetul scade; dacă s-a terminat,
  tool-ul **nu mai rulează**, iar modelul primește `BUDGET_EXHAUSTED: ... escaladează cu create_issue`;
- `create_issue` e permis **și după** epuizare — altfel agentul n-ar mai putea cere ajutor;
- o sarcină = un mesaj al tău în consolă (`budget.Reset()` la fiecare mesaj);
- plasă de siguranță a doua: `MaximumIterationsPerRequest` din MAF = 12 + 3 tururi;
- la demo se poate coborî: `Agent__MaxToolCalls=3` (variabilă de mediu).

După fiecare răspuns consola arată `[buget] 7/12 apeluri de tool, 1/3 încercări de fix`, iar la ieșire
media de pași pe sarcină (C2 cere să fie raportată).

### 3. „Doar fix-ul verificat ajunge în PR” (`VerifiedFixes.cs`)
Când sandbox-ul spune „toate testele trec”, fix-ul se notează: *branch + modificări + commit-ul testat*.
`create_fix_pr` refuză orice altceva: alt fix, alt branch, sau dacă între timp a apărut un commit nou pe
branch. Și deschide **un singur** PR pentru același fix. Deci modelul nu poate „minți” că a verificat.

### 4. Protecții pe repo-ul demo
- tools-urile verifică în cod: branch nou doar `ci-doctor/*`, fără fișiere din `tests/`, `.github/`;
- pe GitHub: ruleset **`protect-main`** — pe `main` nu se poate face push direct, nici șterge, doar prin PR.
  Chiar dacă codul nostru ar avea un bug, GitHub refuză.
- tools-urile cu efect **nu fac retry** (un PR creat de două ori ar fi un dublură).

### 5. Bug reparat: `TestOutputParser`
La pasul 5 parser-ul înțelegea doar formatul scurt al lui `dotnet test`, dar sandbox-ul folosește
`--verbosity normal`. Rezultat: orice rulare apărea „build picat”, deci niciun fix nu era „verificat”.
L-am rescris și am pus teste cu output **real** copiat din sandbox. (La pasul 5, „10/10” venea din
faptul că modelul citea output-ul brut, nu din rezultatul tool-ului.)

## Ce am verificat live
- **S1** (`bug/s1-discount`): 7 apeluri, 1 încercare → **PR #1**, CI verde pe PR.
- **S3** (`bug/s3-flaky`, test cu `Random`): sandbox `repeat: 3` → trece/pică/trece → flaky → **issue #2**, fără PR.
- **Buget epuizat** (`Agent__MaxToolCalls=3`): 3 apeluri, următoarele 2 blocate → **issue #3** + `[RĂSPUNS PARȚIAL]`.
  Consola arată `4/3` pentru că `create_issue` se numără, deși e permis peste limită.

## Ce se întâmplă dacă pică ceva
- **Token fără drept de scriere** → GitHub întoarce 403, tool-ul dă `ok: false`, modelul explică eroarea.
- **Crearea PR-ului pică la jumătate** (branch creat, PR nu) → mesaj „poate fi aplicat parțial, nu repeta”;
  rămâne un branch `ci-doctor/*` orfan, se șterge de mână.
- **Cineva împinge un commit pe branch după verificare** → `create_fix_pr` refuză: fix-ul trebuie reverificat.
- **Modelul ignoră `BUDGET_EXHAUSTED`** → oricum nu mai rulează niciun tool; MAF oprește după 15 tururi.

## Întrebări probabile la prezentare
1. *De ce ReAct și nu Plan-and-Execute?* — Nu știm dinainte ce vom găsi în log; fiecare pas depinde de rezultatul anterior.
2. *Cum știți că agentul nu deschide PR cu un fix neverificat?* — `VerifiedFixes`: verificarea e în cod, nu în prompt.
3. *Ce e un răspuns parțial?* — Ce a aflat până la limită + issue pentru om, marcat explicit `[RĂSPUNS PARȚIAL]`.
4. *Câți pași face în medie?* — S1: 7, S3: 6 (cifrele complete vin la evaluare, pasul 9).
5. *De ce nu face merge?* — Merge-ul e acțiune riscantă: vine la pasul 7, cu aprobare umană (C4).
