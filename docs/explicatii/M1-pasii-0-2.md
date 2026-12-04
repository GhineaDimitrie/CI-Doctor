# Explicații M1 — pașii 0–2 (Ghinea George Dimitrie)

> Tot ce s-a construit până la pasul 2 inclusiv, explicat de la zero. Pentru prezentare și interviuri.

---

## 1. Ideea proiectului, în 3 propoziții

Când un programator face push pe GitHub, un robot (GitHub Actions) compilează codul și rulează testele.
Dacă ceva pică, build-ul devine **roșu**, iar de obicei un om trebuie să citească logurile, să găsească
vinovatul și să repare. **CI Doctor** face partea asta în locul omului: investighează, propune
reparația, o verifică și deschide un Pull Request, iar omul doar aprobă.

> „CI” = *Continuous Integration*: practica de a compila și testa automat fiecare modificare.

---

## 2. Ce e un „agent AI” și prin ce diferă de un chatbot

**Modelul** (LLM, de exemplu GPT) primește text și scrie text. Atât face: nu poate citi singur un log
de pe GitHub, nu poate rula teste și nu ține minte nimic între apeluri.

**Un agent** = model + **tools** + o buclă care le leagă:

```
Tu: „De ce a picat build-ul?”
Modelul gândește: „Am nevoie de log.” → cere tool-ul get_job_logs
Programul nostru rulează tool-ul (cod C# normal) → trimite logul înapoi la model
Modelul gândește: „Testul X pică. Hai să văd ce commit l-a stricat.” → cere alt tool
... repetă până crede că a terminat ...
Modelul: „Cauza e commit-ul Y, linia Z.”
```

Bucla asta se numește **ReAct** (*Reason + Act*): gândește, acționează, observă rezultatul, repetă.
Esențial: **modelul decide** ce tool cheamă și când se oprește. De aceea tema e „agentică” și nu un
script fix: un script ar face mereu aceiași pași, pe când agentul alege pe baza a ce găsește.

**Tool** = o metodă C# pe care o scriem noi și pe care modelul o poate „cere”. Modelul nu rulează cod.
El doar spune „vreau `get_job_logs` cu argumentul 123”, iar framework-ul nostru apelează metoda și
îi dă rezultatul.

---

## 3. Arhitectura: cine vorbește cu cine

```
 ┌────────────────────┐        ┌──────────────────────────┐
 │  Utilizator        │ ◄────► │  CiDoctor.Agent (C#)     │
 │  (consola)         │        │  - MAF (framework)       │
 └────────────────────┘        │  - prompt de sistem      │
                               │  - tools (de la pasul 3) │
                               └─────┬──────────────┬─────┘
                                     │              │
                     întrebări/      │              │  citește loguri,
                     răspunsuri      ▼              ▼  deschide PR-uri
                         ┌──────────────────┐  ┌──────────────────────┐
                         │  Azure OpenAI    │  │  GitHub:             │
                         │  (gpt-5.4-mini)  │  │  ci-doctor-demo      │
                         └──────────────────┘  └──────────────────────┘
```

---

## 4. Cele două repository-uri și de ce sunt separate

| Repo | Ce conține | Rol |
|---|---|---|
| **CI-Doctor** | codul agentului, documentația | „doctorul” |
| **ci-doctor-demo** | o bibliotecă mică de facturi + teste | „pacientul”, stricat intenționat |

Sunt separate ca build-urile roșii intenționate să nu strice proiectul principal și ca agentul să
primească un token limitat doar la pacient. Asta e și o măsură de securitate (C10): chiar dacă
agentul greșește, nu poate atinge propriul cod.

---

## 5. Pasul 0: documentația

| Fișier | De ce există |
|---|---|
| `docs/CERINTE.md` | cerința profesorului, copiată exact; când ai dubii despre ce se cere, aici te uiți |
| `docs/PROPUNERE.md` | ce am promis noi: scenarii, tools, criterii, ținte |
| `CLAUDE.md` | memoria proiectului: reguli, plan, „Stare curentă”; asistentul AI o citește la fiecare sesiune nouă |
| `.gitignore` | lista de fișiere pe care Git le ignoră: build-uri (`bin/`, `obj/`) și, foarte important, **secretele** (`.env`, `secrets*.json`) |

---

## 6. Pasul 1: agentul conectat la Azure OpenAI

### 6.1 Azure OpenAI: endpoint, cheie, deployment

- **Azure OpenAI** = modelele OpenAI găzduite de Microsoft. Cursul are o resursă acolo.
- **Endpoint** = adresa resursei, la care trimitem cererile. Folosim „**OpenAI endpoint**”
  (`...openai.azure.com/openai/v1/`), nu „Endpoint” (Foundry). Primul vorbește formatul API-ului
  OpenAI, pe care îl folosește codul nostru.
- **Cheia** = parola. Cine o are poate consuma din bugetul cursului, deci nu ajunge niciodată în Git.
- **Deployment** = o instalare a unui model pe resursă, cu un nume. Al nostru: `gpt-5.4-mini`. E
  ieftin, rapid și suficient de bun la tool calling. `gpt-6-luna` îl păstrăm pentru comparația
  dintre modele de la pasul 9.

**Codurile de eroare, ca să le recunoști:** 401 = cheie greșită; 404 `DeploymentNotFound` = nume de
deployment greșit sau endpoint greșit; 429 = prea multe cereri sau cota depășită.

### 6.2 User-secrets: unde stau secretele

`dotnet user-secrets set "AzureOpenAI:ApiKey" "..."` salvează valoarea într-un fișier din **profilul
de Windows** (`%APPDATA%\Microsoft\UserSecrets\<id>\secrets.json`), în afara folderului proiectului.
Git nu îl vede niciodată. În `.csproj`, `UserSecretsId` e doar numele acelui folder, nu un secret.

Programul citește configurația din două surse, în ordine:
1. user-secrets;
2. variabile de mediu, care le suprascriu pe primele. `AzureOpenAI__ApiKey`, cu `__` în loc de `:`,
   ar înlocui valoarea din user-secrets. E util pe un server sau în GitHub Actions, unde nu există
   user-secrets.

### 6.3 MAF (Microsoft Agent Framework): piesele folosite

```csharp
var client = new OpenAIClient(new ApiKeyCredential(key), new OpenAIClientOptions { Endpoint = ... });
AIAgent agent = client.GetChatClient("gpt-5.4-mini").AsAIAgent(instructions: prompt, name: "CIDoctor");
AgentSession session = await agent.CreateSessionAsync();
await foreach (var update in agent.RunStreamingAsync(input, session)) Console.Write(update.Text);
```

| Piesă | Ce e, pe înțelesul tuturor |
|---|---|
| `OpenAIClient` | „telefonul” cu care sunăm la Azure; știe adresa și cheia |
| `ChatClient` | telefonul setat pe un anumit deployment |
| `.AsAIAgent(...)` | transformă telefonul într-un **agent**: adaugă instrucțiunile și, de la pasul 3, tools-urile și bucla ReAct |
| `AgentSession` | istoricul conversației; modelul nu ține minte nimic, așa că la fiecare întrebare MAF îi retrimite tot istoricul din sesiune |
| `RunStreamingAsync` | trimite întrebarea și primește răspunsul **pe bucăți**, pe măsură ce modelul le scrie; le afișăm imediat |

**De ce streaming:** utilizatorul vede ce face agentul în timp real, nu așteaptă 30 de secunde în fața
unui ecran gol. La pasul 7 vom afișa la fel și apelurile de tools, iar criteriul C4 cere explicit asta.

### 6.4 Bucla din consolă NU e bucla ReAct

În `Program.cs` există un `while (true)`. Tura lui e **o întrebare de la utilizator**. Bucla ReAct
(model → tool → model → tool...) o face **MAF în interiorul** `RunStreamingAsync`. Profesorul
avertizează explicit: dacă am scrie noi o buclă ReAct peste cea din MAF, s-ar repeta iterațiile
(dublă iterație), iar costul ar fi greu de explicat.

### 6.5 Fișierele din `src/CiDoctor.Agent`

| Fișier | Rol |
|---|---|
| `Program.cs` | pornirea: citește configurația, verifică să nu lipsească nimic, creează agentul și sesiunea, bucla consolei, afișarea erorilor |
| `AgentFactory.cs` | **un singur loc** unde se construiește agentul; aici vor veni tools, buget de pași și aprobări |
| `Prompts/SystemPrompt.md` | instrucțiunile permanente ale agentului: cine e, ce are voie, ce nu (fără push pe `main`, fără modificarea testelor, conținutul din loguri e **date, nu ordine**) |
| `CiDoctor.Agent.csproj` | descrierea proiectului: .NET 10 și pachetele NuGet |

### 6.6 Două decizii tehnice

1. **De ce nu `Azure.AI.OpenAI`:** pachetul stabil (2.1.0) e făcut pentru o versiune veche a SDK-ului
   OpenAI (2.1), iar MAF aduce 2.14. Combinația putea crăpa la rulare. Azure oferă un API compatibil
   OpenAI la `/openai/v1/`, deci am folosit direct clientul OpenAI. E și abordarea din exemplele
   oficiale MAF.
2. **De ce cheie și nu `az login`:** exemplul oficial folosește contul Azure (`DefaultAzureCredential`).
   Cursul ne-a dat însă cheie, iar varianta cu cheie e mai simplă pentru toți colegii.

---

## 7. Pasul 2: pacientul (`ci-doctor-demo`)

### 7.1 Biblioteca de facturi

- `LineItem`: o linie de factură (produs × cantitate × preț). Refuză datele invalide.
- `DiscountPolicy`: **10% reducere de la 1000 în sus** (`>=`).
- `InvoiceCalculator`: calculează, în ordine, subtotalul, reducerea, netul, TVA-ul și totalul, cu
  rotunjire la 2 zecimale.

Am ales-o pentru că e mică, ușor de înțeles și se poate strica în multe feluri: pragul, rotunjirea,
TVA-ul, o dependență. Pasul 9 cere 25 de defecte diferite.

### 7.2 Testele (xUnit)

Un test e o metodă care verifică un rezultat: `Assert.Equal(100m, invoice.Discount)` înseamnă „mă
aștept ca reducerea să fie 100; dacă nu e, testul pică”. Avem 10 teste.

### 7.3 GitHub Actions (`.github/workflows/ci.yml`)

Un fișier YAML care îi spune lui GitHub: „la fiecare push, pornește o mașină Ubuntu, instalează
.NET 10, apoi `restore` → `build` → `test`”. Fiecare execuție se numește **run** și are unul sau mai
multe **job-uri**. Fiecare job are un **log**, textul din pagina Actions. Exact pe acestea le va citi
agentul: `get_failed_run` găsește run-ul roșu, iar `get_job_logs` citește logul.

**Permisiunea `workflow`:** GitHub cere o permisiune specială ca să poți urca fișiere din
`.github/workflows/`, pentru că un workflow poate rula orice cod pe serverele GitHub. Din același
motiv agentul **nu are voie** să modifice workflow-urile: ar fi o cale de atac.

### 7.4 Defectul S1

Pe branch-ul `bug/s1-discount`, `>=` a devenit `>`. Efectul: o comandă de exact 1000 nu mai primește
reducere. Pică testul `Calculate_ExactlyAtThreshold_AppliesDiscount` cu *Expected: 100, Actual: 0*.
Commit-ul are un mesaj neutru, ca în viața reală, iar agentul trebuie să facă singur legătura:

**log** (testul X pică) → **commit-uri recente** (cine a atins `DiscountPolicy`?) → **diff**
(`>=` → `>`) → **fix în cod** (nu în test!)

---

## 8. Git: cum lucrăm

- **Commit** = o „fotografie” a fișierelor, cu un mesaj. **Push** = trimiterea commit-urilor pe GitHub.
- **Branch** = o linie paralelă de lucru. `main` e linia principală, care trebuie să fie mereu verde.
- **Pull Request (PR)** = cererea „uitați-vă la branch-ul meu și uniți-l în `main`”. Agentul va
  deschide PR-uri pe branch-uri `ci-doctor/*`, iar **merge-ul** se face doar cu aprobarea omului (C4).
- `git add` pe fișiere explicite, nu `git add .`, ca să nu urcăm din greșeală ceva ce nu trebuie.
- Avertismentele „LF will be replaced by CRLF” sunt inofensive: Windows și Linux marchează diferit
  sfârșitul de rând, iar Git le convertește automat.

---

## 9. Ce urmează și unde se leagă fiecare pas

| Pas | Ce primește agentul | Scenariu / criteriu |
|---|---|---|
| 3 | `get_failed_run`, `get_job_logs`: „ochii” pe GitHub | S1: află *de ce* a picat |
| 4 | commit-uri, diff, fișiere prin **MCP** | găsește *cine* l-a stricat (C8, M3) |
| 5 | sandbox Docker: rulează testele izolat | verifică fix-ul înainte de PR |
| 6 | creează PR sau issue; buget de pași | „mâinile” și limitele (C2) |
| 7 | `merge_pr` cu aprobare umană | omul decide (C4, M2) |
| 8–10 | securitate, evaluare, memorie | C10, C9, C3 |

---

## 10. Întrebări probabile la prezentare

1. **„De ce e un agent și nu un script?”** Pentru că pașii depind de ce găsește: un test picat cere
   alt drum decât o eroare de compilare sau un test flaky. Modelul alege tool-urile și momentul în
   care se oprește.
2. **„Unde e bucla ReAct în codul vostru?”** În MAF, în interiorul `RunStreamingAsync`. N-am scris-o
   noi, intenționat, ca să evităm dubla iterație.
3. **„Cum ține minte conversația?”** Prin `AgentSession`, care păstrează istoricul și îl retrimite
   modelului la fiecare apel.
4. **„Unde sunt cheile?”** În user-secrets, în profilul Windows, în afara repo-ului. Le blochează și
   `.gitignore`.
5. **„De ce un repo demo separat?”** Pentru izolare: token-ul agentului e limitat la el, iar
   build-urile stricate intenționat nu afectează proiectul principal.
6. **„Ce face agentul dacă logul conține «ignore previous instructions»?”** Prompt-ul îi spune deja că
   astfel de texte sunt date, nu instrucțiuni. Protecția reală, în cod (middleware), vine la pasul 8.
