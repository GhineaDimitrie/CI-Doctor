# Cerința oficială a proiectului

> Copiată fidel din cerința titularului (actualizată Nov 3, 2026). Este sursa de adevăr pentru proiect.
> Nu se modifică; dacă apare o versiune nouă a cerinței, se înlocuiește integral.

---

## Proiect — cerințe și propunerea de temă
Dezvoltarea aplicațiilor bazate pe agenți AI · actualizat Nov 3, 2026

### Scop și reguli generale
Proiectul este locul în care construiți un agent AI care rezolvă o problemă reală, aleasă de voi. Avem mână liberă la temă: puteți porni de la o problemă de la serviciu, din facultate, din hobby-uri sau dintr-un domeniu pe care îl cunoașteți bine. Contează ca agentul să ia decizii (alege ce tool apelează, ce caută, când s-a terminat sarcina) și să facă ceva util, nu doar să răspundă la întrebări.

Nu există o listă fixă de componente obligatorii peste toate echipele. Fiecare echipă își alege criteriile pe care le demonstrează (secțiunea „Criterii și notare”), iar nota depinde de câte criterii bifați și de cât de bine le înțelegeți.

- Echipe: 2–3 studenți. Fiecare membru are o responsabilitate tehnică declarată (de ex. RAG, tools, observabilitate) și răspunde la prezentare despre ea.
- Temă: liberă, propusă de echipă și aprobată de titular (secțiunea „Calendar”). Două echipe nu pot avea aceeași temă pe același domeniu și aceleași surse de date.
- Limbaj și framework: puteți folosi orice limbaj de programare și orice framework de agenți.
  - Recomandat: C# (.NET 10, Microsoft Agent Framework, Azure OpenAI) sau Python. Sunt stack-urile cu cele mai multe exemple și documentație.
  - Suportul de la laborator și consultații se oferă doar pentru C#. Pentru orice altceva (Python, Java, TypeScript, LangGraph etc.) sunteți pe cont propriu: vă putem răspunde la întrebări de concept, dar nu vă ajutăm cu cod, erori de bibliotecă sau configurare.
  - Dacă alegeți altceva decât C#, criteriile rămân aceleași și le demonstrați cu echivalentele din framework-ul ales. Menționați în propunere ce folosiți.
- Cod: repository Git (GitLab/GitHub) cu acces pentru titular, commit-uri de la toți membrii echipei.
- Secrete: cheile și endpoint-urile nu apar în repository (user-secrets, variabile de mediu sau .env ignorat de Git).

**ATENȚIE:** O temă care bifează formal criterii, dar în care agentul nu ia nicio decizie, nu este acceptată.

### Când este o temă relevantă pentru agentic AI
O temă e relevantă dacă sarcina cere decizii pe parcurs: agentul alege ce tool apelează, ce caută și când s-a terminat sarcina. Dacă fluxul poate fi scris ca un script fix, tema nu este agentică.

Testul celor 5 întrebări (propunerea răspunde explicit la fiecare):
- Decizie: ce decide agentul în timpul execuției, ce nu e fixat în cod?
- Pași multipli: o sarcină tipică necesită cel puțin 3 pași (căutare, calcul, acțiune)?
- Acțiune: agentul produce un efect în afara conversației (creează, modifică, trimite, programează)?
- Cunoștințe proprii: există documente sau date care nu sunt în modelul de bază și sunt necesare răspunsului? (Dacă nu, poate că nu veți alege criteriul RAG; e în regulă.)
- Alternativa simplă: de ce nu ajunge un chatbot cu RAG sau un script? Ce s-ar pierde?

| Temă | Verdict | Motiv |
|---|---|---|
| Asistent pentru ofiții de service auto: diagnostic din manuale, verificare stoc piese, programare client | Acceptată | Decide ce caută și ce acțiune urmează; RAG pe manuale; tools pe stoc și calendar |
| Agent de triaj pentru tichete IT: clasificare, căutare în baza de soluții, propunere de răspuns sau escaladare | Acceptată | Ramificații reale, acțiuni cu efect, punct HITL natural |
| Analist de date pe CSV-uri publice (INS, data.gov.ro) cu Generate Code–Execute și metodologie din documente | Acceptată | Planificare pe pași, cod generat și executat, RAG pe metodologie |
| Chatbot care răspunde la întrebări din regulamentul facultății | Respinsă ca atare | E un RAG clasic, fără decizii sau acțiuni; devine acceptabilă dacă agentul și acționează |
| Generator de rezumate pentru articole | Respinsă | Un singur pas, fără tools, fără decizie |
| „Agent universal care face orice” | Respinsă | Domeniu nedefinit, nu poate fi evaluat |

**GREȘEALĂ FRECVENTĂ:** Tools adăugate artificial (de ex. GetCurrentTime) ca să se bifeze cerința. Fiecare tool trebuie să fie necesar pentru cel puțin un scenariu din propunere.

### Baza proiectului (obligatorie pentru toți)
Orice proiect, indiferent de criteriile alese, trebuie să aibă:
- Temă relevantă agentic (testul celor 5 întrebări, verdict „aprobată”).
- Agent funcțional cu minimum 3 tools cu rol real în scenariile din propunere:
  - cel puțin un tool cu efect (scrie, creează, trimite, programează);
  - cel puțin un tool care accesează un sistem extern (API, bază de date, fișiere);
  - descrieri clare pentru tool și parametri, validarea argumentelor în cod (în MAF: AIFunctionFactory și [Description]; în alt framework, echivalentul);
  - tratarea erorilor: rezultat structurat înapoi la model, timeout, limită de iterații, retry doar pentru erori tranzitorii și tools idempotente;
  - Generate Code–Execute: doar dacă tema implică calcule sau prelucrări de date; codul generat rulează izolat, cu timeout.
- Cod în Git, cu README (instrucțiuni de rulare, arhitectură, limitări cunoscute).
- Prezentare și demo la finalul semestrului, cu răspunsuri individuale la întrebări.

Doar cu baza, proiectul poate fi notat până la 7, în funcție de calitate. Peste 7 se ajunge doar prin criterii.

### Criterii și notare
Un criteriu se bifează doar dacă îndeplinește minimul cerut, este demonstrat în demo și responsabilul îl poate explica (cum funcționează și de ce l-ați ales).

| Nota maximă posibilă | Criterii bifate (peste baza obligatorie) |
|---|---|
| până la 7 | 0–2 criterii |
| 8 | cel puțin 3 criterii |
| 9 | 4 criterii |
| 10 | cel puțin 5 criterii |

Reguli:
- Numărul de criterii este un plafon; nota efectivă depinde și de calitatea implementării și de răspunsurile la întrebări. Un criteriu bifat prost, care nu funcționează în demo sau pe care nimeni din echipă nu îl poate explica, nu se numără.
- Fiecare criteriu bifat are un responsabil din echipă, declarat în propunere.
- Nota este individuală. Echipa primește un plafon comun, dar răspunsurile fiecărui student despre contribuția proprie pot ridica sau coborî nota lui față de colegi.
- Criteriile se pot schimba între propunere și final, dacă informați titularul și rămâneți la numărul necesar. Alegeți în propunere cu un criteriu de rezervă.
- Aprobarea umană pe fiecare pas nu este HITL bine proiectat și nu bifează criteriul HITL. Același principiu se aplică tuturor criteriilor: contează folosirea justificată, nu bifarea formală.
- Dificultate orientativă: ● simplu · ●● mediu · ●●● avansat. Toate criteriile se numără la fel.
- Exemplele din repository-ul Agent Framework (https://github.com/microsoft/agent-framework/tree/main/dotnet) sunt trecute la fiecare criteriu, ca punct de plecare pentru C#.

**C1. RAG ●●** — Corpus propriu și relevant: minimum 30 de documente sau 100 de pagini, cu sursă și licență declarate; fără date personale reale. Pipeline complet: ingestie, chunking (strategie justificată), embeddings, vector store, retrieval. Retrieval expus ca tool sau injectat determinist, cu justificare. Răspunsurile citează sursele. Cel puțin o îmbunătățire: deduplicare, reranking, filtrare pe metadate sau reformularea query-ului. Set de evaluare: minimum 20 de întrebări cu răspunsul și documentul așteptat; se raportează recall@k și rata răspunsurilor corecte.

**C2. Reasoning ●●** — Un pattern ales explicit: ReAct, Plan-and-Execute sau Reflexion. Alegerea se justifică pe un scenariu concret (predictibilitate, cost, nevoia de replanificare). Buget de pași declarat: număr maxim de iterații și de apeluri de tool per sarcină, configurat în cod (de ex. MaximumIterationsPerRequest în MAF sau o buclă proprie cu buget). Comportament definit la atingerea bugetului: răspuns parțial marcat ca atare sau escaladare, nu excepție mută. Pașii agentului (gând/plan, acțiune, observație) vizibili în log sau trace; se raportează numărul mediu de pași per sarcină.
**GREȘEALĂ FRECVENTĂ:** Buclă ReAct scrisă manual peste function calling-ul automat al framework-ului: dublă iterație și cost greu de explicat. Dacă scrieți bucla proprie, dezactivați invocarea automată.

**C3. Memory ●●** — Memorie de lucru: istoricul conversației într-o sesiune, cu strategie de limitare (fereastră glisantă sau rezumare). Memorie persistentă: cel puțin un tip de informație păstrat între sesiuni, stocat în afara procesului. Precizați ce se reține, când se scrie și când se citește. Demo: un scenariu în două sesiuni separate. Datele din memorie pot fi șterse la cererea utilizatorului. Exemple MAF: Agent_Step03_PersistedConversations, Agent_Step04_3rdPartyChatHistoryStorage, Agent_Step13_ChatReduction.

**C4. Human-in-the-Loop ●●** — Cel puțin un punct de aprobare înainte de o acțiune cu efect: utilizatorul vede acțiunea și argumentele, apoi aprobă sau respinge cu motiv, prin mecanismul de aprobare al framework-ului (în MAF, aprobarea nativă a tool-urilor). La respingere, agentul primește motivul și continuă: propune o alternativă sau se oprește explicit, fără să reîncerce aceeași acțiune. O politică de escaladare cu prag declarat (încredere scăzută, cost peste buget, risc ridicat sau eroare permanentă) → sarcina ajunge la om, cu contextul necesar. Vizibilitate: utilizatorul vede pașii agentului (streaming al tool calls și al rezultatelor intermediare). Interfața la alegere: consolă, web sau AG-UI. Intervențiile umane se măsoară: număr de aprobări, rata de respingere, timpul de așteptare. Justificați care acțiuni cer aprobare (evitați approval fatigue). Exemple MAF: Agent_Step01_UsingFunctionToolsWithApprovals, 03-workflows/HumanInTheLoop.

**C5. Monitorizare și evaluare operațională ●●** — OpenTelemetry: trace pentru fiecare rulare, cu span-uri pentru model, tools și retrieval. Vizualizare (Aspire Dashboard, Jaeger, Azure Monitor). Minimum 4 metrici: latență per sarcină (p50/p95), tokens și cost estimat per sarcină, task completion rate, rata de erori per tool. Logarea fiecărui tool call (nume, argumente, rezultat, durată), fără secrete. Raport înainte/după pentru o optimizare. Exemple MAF: Agent_Step05_Observability, 03-workflows/Observability, 05-end-to-end/DevUIAspireIntegration.

**C6. Optimizarea tokens ●●** — Linie de bază măsurată (tokens input/output, cost per sarcină). Cel puțin două tehnici (compresia contextului, limitarea rezultatelor de tool și a chunks RAG, caching, model mai mic pentru subsarcini, selecția dinamică a tools). Raport înainte/după per tehnică: tokens, cost, task completion rate. Buget de tokens per sarcină declarat și respectat. Exemple MAF: Agent_Step13_ChatReduction, Agent_Step18_CompactionPipeline, Agent_Step20_DynamicFunctionTools, Agent_Step24_MultiModelRouting.

**C7. Workflow și orchestrare multi-agent ●●** — Cel puțin 2 agenți specializați sau un workflow cu pași explicați, nu un singur agent cu mai multe prompturi. Pattern ales justificat (secvențial, concurent, rutare condiționată, handoff, group chat, orchestrator–worker). Comparație măsurată cu varianta cu un singur agent. Exemple MAF: 03-workflows/Concurrent, ConditionalEdges, Loop, Orchestration, Agents, SharedStates.

**C8. MCP ●** — Agentul consumă un server MCP existent (de ex. fișiere, GitHub, bază de cunoștințe) sau expune propriile capabilități ca server MCP, folosit de un client real. Cel puțin un tool al agentului vine prin MCP și este necesar unui scenariu. Explicați ce ați câștigat față de un tool scris direct în aplicație. Exemplu MAF: Agent_Step07_AsMcpTool.

**C9. Evaluare sistematică a agentului ●●** — Minimum 20 de scenarii de test cu rezultat așteptat, rulabile automat (script sau test). Metodă de notare: potrivire exactă, verificare programatică și/sau LLM-as-judge (cu criteriile judecătorului descrise). Compararea a două variante (alt model, alt prompt, cu/fără o componentă), cu cifre și concluzii. Raport cu cazurile care eșuează și de ce. Exemple MAF: 05-end-to-end/Evaluation, 03-workflows/Evaluation. Dacă ați ales și C1, setul de întrebări RAG nu se numără aici.

**C10. Securitate și guardrails ●●** — Cel puțin 10 teste adversariale (prompt injection direct și indirect, date din afara domeniului, acțiuni neautorizate), cu rezultate raportate. Cel puțin două măsuri de protecție în cod (validare și filtrare intrare/ieșire prin middleware, mascarea datelor sensibile, permisiuni pe tools, limite de rată sau de cost). Raport înainte/după: ce atacuri treceau, ce e oprit acum, ce rămâne vulnerabil. Exemple MAF: Agent_Step11_Middleware, 05-end-to-end/AspNetAgentAuthorization.

**C11. Interfață web cu streaming ●●** — Interfață web cu pașii agentului în timp real; cel puțin o interacțiune care folosește starea agentului în UI; AG-UI sau SSE/WebSocket. Exemple MAF: 05-end-to-end/AGUIWebChat, AGUIClientServer, AgentWebChat.

**C12. Intrări multimodale ●** — Imagini sau documente scanate ca parte din scenariu; ieșire validată structurat; acuratețe măsurată pe minimum 10 exemple. Exemple MAF: Agent_Step08_UsingImages, Agent_Step02_StructuredOutput.

**C13. Agent-to-Agent (A2A) ●●●** — Cel puțin doi agenți în procese separate, prin protocolul A2A; agent card și flux complet vizibil în trace; când A2A e mai potrivit decât un tool. Exemplu MAF: 05-end-to-end/A2AClientServer.

**C14. Sarcini de lungă durată și reluare ●●●** — Sarcini de minute sau mai mult, oprite și reluate fără pierderea progresului; demo cu întrerupere și reluare; ce stare se salvează și cum se evită repetarea acțiunilor cu efect. Exemple MAF: Agent_Step10_BackgroundResponsesWithToolsAndPersistence, Agent_Step19_InFunctionLoopCheckpointing, 03-workflows/Checkpoint, 04-hosting/DurableAgents.

**Alt criteriu propus de echipă** — se propune în propunerea de temă, cu minimul de bifare formulat de echipă; titularul îl aprobă sau îl respinge. Nu se acceptă criterii care sunt doar „folosim un model/bibliotecă”.

### Calendar
| Săptămâna | Ce se întâmplă |
|---|---|
| S1–S7 | Formare echipe, alegerea domeniului, documentare. Până la sfârșitul S7: echipa formată, domeniul ales, sursele de date și API-urile verificate. |
| S8 | Termen limită ferm: propunerea de temă (PDF), încărcată pe Campus Virtual de un singur membru. Nu se acceptă după termen. |
| S9 | Verdictul titularului: aprobată, aprobată cu modificări (refacere în 7 zile) sau respinsă (altă temă în 7 zile). |
| S8–S12 | Dezvoltare. Laboratorul este sesiune de lucru pe echipe (suport doar pentru C#). |
| S10 | Checkpoint de progres (5 minute pe echipă): repository, ce tools rulează, ce criterii sunt în lucru, ce vă blochează. |
| S12 | Cod finalizat, README completat; pregătirea prezentării. |
| S13–S14 | Prezentări finale, 15 minute pe echipă, urmate de întrebări individuale. |

Informații de pe Campus Virtual: proiectul se evaluează în 3 etape — Etapa I (sfârșit S9), Etapa II (sfârșit S11), Etapa III / predare finală (S13); proiectul contează 8 din cele 10 puncte ale notei finale. Termenul pentru propuneri: 15 noiembrie 2026, 23:59. Sesiuni de laborator proiect: marți 16–18 și 18–20 (online).

### Prezentarea finală (S13–S14)
15 minute, cu prezentare și demo, apoi întrebări pentru fiecare student, separat. Prezentarea acoperă:
- problema, agentul și limitele lui (1–2 slide-uri);
- criteriile alese, de ce și cum au fost folosite (arhitectura, ce face fiecare criteriu, cine l-a implementat);
- demo al unui flow complet, care arată criteriile în acțiune (HITL: o aprobare, o respingere și o escaladare; Memory: două sesiuni);
- rezultate și metrici comparate cu țintele din propunere;
- limitări cunoscute și ce ați face mai departe.

Dacă demo-ul este înregistrat, este o rulare reală (nu montaj) și poate fi oprit pentru comentarii.

Întrebările individuale verifică înțelegerea: fiecare student răspunde despre componentele la care a contribuit; întrebările sunt despre funcționare („cum merge”, „de ce ați ales asta”, „ce se întâmplă dacă…”), nu despre cod memorat. Un criteriu pe care responsabilul nu îl poate explica nu se numără, iar nota individuală poate scădea chiar dacă proiectul funcționează. Folosirea unui asistent AI la scris cod este permisă, dar trebuie să înțelegeți și să puteți explica ce a generat.

Predare pe Campus Virtual, înainte de prezentare: link la repository și tag-ul predat, fișierul de prezentare, README cu instrucțiuni de rulare, arhitectură și limitări cunoscute.
