# Hackdot – instruktioner för Claude

## ⚠️ Git: endast kontot `dradwul` får committa

Det här är ett personligt projekt. **Alla commits ska göras av GitHub-kontot `dradwul` – ingen annan identitet.**

- Repot har en lokal git-identitet (`git config --local user.name` / `user.email`) som pekar på `dradwul`.
  Kontrollera den innan **varje** commit:
  ```bash
  git config --local user.name
  git config --local user.email
  ```
  Saknas den, eller pekar den på något annat än `dradwul`: **committa inte** – fråga användaren.
- Committa aldrig med jobbidentiteten (t.ex. en `@iosoft.se`-adress) eller med den globala git-configen.
  Använd inte heller `--author`, `-c user.name=…` eller miljövariabler för att byta identitet.
- Lägg **inte** till `Co-Authored-By:`-rader eller andra medförfattare i commit-meddelanden. `dradwul` är enda författare.
- Pusha bara när användaren ber om det.

## Projektet

Hackdot (logga: `hack.` / `hackdot`) är ett mobile-first, pedagogiskt CTF-/etisk hackning-spel.
Spelaren använder ett simulerat skrivbords-OS ("DotOS") med terminal, filutforskare, uppdragsapp och guide.
Allt körs i webbläsaren – inget riktigt nätverk eller filsystem används.

- **Stack:** .NET 10 (LTS), Blazor WebAssembly Standalone, PWA. Inga tunga UI-bibliotek – egen, lättviktig CSS.
- **Språk:** Appen är på **engelska** (UI, terminalutskrifter, uppdrag, filinnehåll). Kod, identifierare och
  kodkommentarer skrivs också på engelska. Svenska ska kunna läggas till senare – se *Lokalisering* nedan.

```
Hackdot.slnx
src/
  Hackdot/              Blazor WASM PWA (UI)
    Components/Shell/   Skrivbord, fönster, docka, logga, ikoner
    Components/Apps/    Apparna: Mail, Mission, Terminal, Browser, Files, Guide, dotNote
    Services/           UI-tjänster (t.ex. ShellService = fönsterhantering)
    wwwroot/            index.html, app.css (globala tokens), manifest, service worker, ikoner
  Hackdot.Core/         Ren C#-logik utan Blazor-beroenden – ska vara enhetstestbar
    Models/             Domänmodeller (virtuellt filsystem, uppdrag, …)
    Services/           Logik (VirtualPath, filsystem, kommandotolk, spelstatus, …)
    Data/Missions/      Banor som JSON – bäddas in som EmbeddedResource
tests/
  Hackdot.Core.Tests/   xUnit-tester för Hackdot.Core
```

## Kommandon

```bash
dotnet build Hackdot.slnx
dotnet test Hackdot.slnx
dotnet watch --project src/Hackdot      # http://localhost:5282
```

## Versioner och changelog

- Versionen står i `<Version>` i `src/Hackdot/Hackdot.csproj` och visas längst ner på skrivbordet, under "Install as app" (med länk till
  `CHANGELOG.md` på GitHub). Bygget lägger till git-commiten efter `+`, som visas i länkens tooltip.
- Varje release (push till `main` som spelaren märker) får en ny version och en rad i `CHANGELOG.md`, skriven för
  spelaren på engelska: **minor** (1.4.0 → 1.5.0) för nya uppdrag/funktioner, **patch** (1.4.0 → 1.4.1) för rättningar.
- `ROADMAP.md` listar det som är bestämt – t.ex. att **svenska ska göras** (men inte förrän användaren säger till) –
  och idéer som inte är bestämda. Flytta det som blir klart därifrån till changelogen.

## Lokalisering

Engelska (`en`) är standardspråk och fallback. Bygg allt så att fler språk – först svenska (`sv`) – kan läggas
till utan kodändringar, i första hand för uppdragsbeskrivningar, ledtrådar och UI.

- **Inga hårdkodade användartexter** i komponenter eller tjänster. Använd `IStringLocalizer<T>` med `.resx`:
  - UI: `src/Hackdot/Resources/SharedResource.resx` via `IStringLocalizer<SharedResource>`.
  - Core (terminalens meddelanden, hjälptexter, felmeddelanden): `.resx` under `src/Hackdot.Core/Resources/`.
  - Ett nytt språk = en ny `*.sv.resx` bredvid den engelska. Nycklar namnges hierarkiskt, t.ex. `App.Terminal.Title`.
- **Uppdrag i JSON:** textfält (titel, berättelse, ledtrådar, m.m.) är *lokaliserbar text* – antingen en vanlig
  sträng (= engelska) eller ett objekt per språk: `{ "en": "…", "sv": "…" }`. Saknas språket används engelska.
- **Översätts aldrig:** kommandonamn och flaggor (`ls -la`), fil- och mappnamn, flaggor (`FLAG{…}`), lösenord och
  Linux-formaterad utdata (t.ex. kolumnerna i `ls -l`). Förklarande meddelanden och hjälptexter översätts.
- Formatera datum/tal kulturmedvetet där de visas för spelaren; i simulerad Linux-utdata används invariant format.

## Banor (uppdrag)

En bana = en JSON-fil i `src/Hackdot.Core/Data/Missions/` (`NN-namn.json`), modell: `MissionDefinition`.

- `id` är stabilt (sparade framsteg använder det) – ändra aldrig ett släppt id. `order` styr ordning och upplåsning.
- Exakt **3 ledtrådar**: 1) begreppet/idén, 2) vilket kommando/verktyg, 3) exakt var flaggan finns.
- **Stjärnor:** 1 = löst, 2 = utan ledtrådar, 3 = dessutom högst `commandLimit` kommandon. Uppdrag med `bookmarks` (Browser) saknar
  `commandLimit`; där gäller inga felaktiga flaggor. Gränsen ska ge minst tre kommandon till godo mot lösningen i
  `EmbeddedMissions_CanBeSolvedInTheTerminal` (testas). En omgång = `MissionRun`, som lever lika länge som maskinen. Vid omspel
  ("Play again") måste flaggan ha visats igen: en ny app som visar filer eller text anropar `GameService.RecordShown`.
- `fileSystem` läggs ovanpå basen (`Data/FileSystems/base.json`). Långa filer genereras med
  `"generate": { "kind": "authLog", "lines": 1500, "seed": 1, "inserts": [...] }`.
- `fileSystem.processes` (`pid`, `user`, `command`, ev. `cpu`/`memory`) är det som `ps` visar; basen har några vanliga.
- `network` (valfritt) ger fler maskiner: `address` (spelarens, standard `192.0.2.5`), `services` på spelarens maskin
  (standard ssh + http) och `hosts` med `hostname`, `address`, `services` (`port`, `name`, `version`, ev. `root`) och
  `fileSystem` ovanpå `Data/FileSystems/server.json`. `ssh` kräver en tjänst `ssh` och ett konto med lösenord; `curl`
  läser webbmappen (`/var/www/html`) och visar bara filer som alla får läsa. Validering följer lösenord mellan maskiner
  och räknar webbsidor och `version`-texter som publika. Använd RFC 5737-adresser (`192.0.2.0/24` är labbnätet).
- **Webbplatser:** Browser-appen (`WebBrowser` + `HtmlPage` i `Services/Web`) och `curl` delar `WebServer`. En webbtjänst kan ha
  `site` (`SiteDefinition`): `loginPage`, `homePage`, `accounts`, `protected` (sidor som kräver inloggning) och `records`
  (`/payslip?id=1007` → `1007.html` i en mapp utanför webbmappen, utan ägarkontroll). Formulär skickar `username`/`password`
  till `/login`; `/logout` loggar ut. Bara ofarliga HTML-element ritas, skript körs aldrig. Sidornas klasser: `brand`, `card`,
  `muted`, `proof`. Uppdragets `bookmarks` (`title`, `url`) visas på webbläsarens startsida. Lägg banans lösning i
  `WebBrowserTests` om den inte går att lösa i terminalen.
- **SQL-injektion:** `site.database` (tabeller med `columns`/`rows`), `loginQuery` (ersätter `accounts`) och `searches`
  (`/search?q=`) klistrar in spelarens text rakt i frågan, som `MiniSql` tolkar och kör på riktigt (bara `SELECT`, fel som i
  SQLite, `sqlite_master` finns). Resultatsidan (`page`, utanför webbmappen) har `{results}`. Valideringen antar att en
  sådan sida kan utnyttjas – bevisa det i `SqlInjectionTests`. `gobuster` använder `/usr/share/wordlists/web.txt` i basen.
- **Kakor och XSS:** `site.cookies` ges till nya besökare och `cookiePages` (`path`, `cookie`, `value`, ev. `base64`, `denied`)
  öppnas av rätt kakvärde; spelaren ändrar kakor under **Cookies** i Browser. `site.messages` (`path`, `page` med `{messages}`,
  `store`, ev. `removes` = naivt filter, `visitor.cookies`) visar besökares text ofiltrerad. Skript i meddelanden körs **aldrig**
  på riktigt: `PageScripts` tolkar dem själv och ger bara en lista med händelser, för spelaren och för `visitor`. Besök på en
  maskin skrivs i `/var/log/nginx/access.log` om uppdraget har lagt dit filen. Lösningarna bevisas i `CookieAndScriptTests`.
- **Lösenordsknäckning:** `john` och `sha256sum` räknar riktig SHA-256 (`PasswordHash` i Core). Lägg hashen i en fil
  (`namn:hash`) – valideringen godtar ett konto om spelaren kan läsa både hashen och ordet bakom lösenordet, ev. med
  versal, `1`, `123`, `!`, år 2018–2026 eller år + `!` (`--rules`). Standardlistan ligger i `base.json`
  (`/usr/share/wordlists/common.txt`).
- **Från användare till root:** en fil med `runs` (rader) är ett kompilerat program: det kör raderna och följer set-user-ID, med
  startarens `PATH` (vanliga skript ignorerar set-user-ID). Skriv samma rader i `content` med `\u0000` emellan, så att `strings`
  hittar dem. Ett kommando som startar ett skal använder `CommandInterpreter.OpenShell`; `less` och `tar --checkpoint-action` kör
  kommandon med `RunLines`. `sudo` och cron börjar med ren `PATH`. Valideringen antar att korta namn i `runs` och `tar … *` i en
  skrivbar mapp kan utnyttjas – bevisa det i `ShellEscapeTests`.
- Texter får innehålla `` `backticks` `` för kommandon/sökvägar, `**fetstil**`, `*kursiv*` och tomrad för nytt stycke.
- Uppdragets `skills` länkar till Guide-appen: ett kommandonamn (`ls -a` → `ls`) eller ett ämnes-`id` i
  `Data/Guide/topics.json` (t.ex. `pipes`). `GuideTests` kontrollerar att varje skill har en guide-post.
- Uppdragets `techniques` är id:n på teknikkort i `Data/Guide/cards.json` (minst ett per uppdrag) – kortet samlas när
  uppdraget klaras. `chapter` (standard 1) styr kapitelprestationerna. `TechniqueCardTests` kontrollerar kopplingarna.
- Uppdragets `mails` (Mail-appen): ett `"trigger": "assigned"`-mejl (jobbet, kommer när uppdraget låses upp) och ett
  `"solved"`-mejl (en reaktion). `from` = namn (översätts inte), `role`/`subject`/`body` = lokaliserbar text.
  Återkommande personer på DotTech: Vera Lind (säkerhetschef, ger uppdragen), Jonas Berg (IT), Sam Nilsson (admin),
  Max Ek och Kim (praktikanter), Robin Holm (utvecklare), Priya Shah (HR). `MailTests` kräver båda mejlen.
  Riktiga mejl kommer alltid från `@dottech.example` (`address` behövs bara om namnet inte ger rätt adress) och får ha
  en länk (`linkText`, ev. `linkUrl`). `subject`/`body` får innehålla `{player}` = spelarens förnamn (från
  inloggningen; `MailTests` stoppar andra `{…}`).
- **Ranker och befordringar:** `Ranks.All` i Core. Stegen ska vara längre än spelet: dagens uppdrag räcker nätt
  och jämnt till Principal Architect, och det ska komma en befordran ungefär varje eller vartannat kapitel (`AchievementTests`). Varje
  rank över Intern har ett mejl i `Data/Mail/promotions.json` och `Rank.{id}`/`Rank.{id}.Description` i
  `SharedResource.resx`. En ny rank visas med `PromotionCard` (inte som notis).
- **Phishing-mejl** ligger i `Data/Mail/phishing.json`: varje mejl kommer efter att uppdraget i `arrivesAfter` klarats,
  har en look-alike-adress (aldrig `@dottech.example`), en `bait`-knapp och minst två `redFlags`. Spelaren anmäler
  (`points`) eller går i fällan. Riktiga och falska mejl ska se likadana ut i appen – inget får avslöja svaret utom detaljerna.

## Guide-appen

- **Learn:** ämnen i `src/Hackdot.Core/Data/Guide/topics.json` (lokaliserbar text som uppdragen). Exempelkommandona
  ska fungera på basfilsystemet utan fel – det testas.
- **Tools** (lathunden): `Data/Guide/tools.json`, grupperat efter stegen i ett säkerhetstest. Varje nytt kommando ska läggas in
  där (`GuideTests` kräver det). Vilka uppdrag som använder ett verktyg räknas fram ur `skills` och `bookmarks`.
- **Commands:** byggs från terminalens egna kommandon och hjälptexter (`TerminalResources.resx`) – lägg aldrig in
  kommandodokumentation på två ställen.
- **Hjälp för nya spelare** (`SettingsService`, `hackdot.settings.v1`): rundtur efter första inloggningen, ett
  "How to use"-kort första gången en app öppnas (och via ⓘ) och prickar på oprövade appar. En ny app behöver en
  `Tip.{AppId}`-text i `SharedResource.resx`. Inställningarna (Settings-appen) ligger i `PlayerSettings` i Core.
- **dotNote** (egen app, `NotesService` + `Notebook` i Core): flera anteckningar i `localStorage`
  (`hackdot.notebook.v1`; den gamla `hackdot.notes.v1` blir Scratch). "Save to dotNote" i terminalen och Mail
  hamnar i en anteckning för det aktiva uppdraget.
- **Lagring:** allt som hör till spelaren sparas via `IPlayerStorage` (`Services/Saving` i Core, `BrowserStorage` i UI) – anropa
  aldrig `localStorage` direkt. En ny sorts data behöver en nyckel i `SaveKeys` (släppta namn ändras aldrig) och en kontroll i
  `Backup.IsUsable`, så att den följer med i "Backup" i Settings. Fönsterstorlekar och bakgrundsbild hör till enheten.
- **Hemligheter:** `CommandInterpreter.HiddenCommands` fungerar när de skrivs men syns inte i `help`, Tab eller Guide.
  `dotsnake` (ledtråd i `/usr/games`) öppnar dotSnake (`SnakeGame` i Core, `SnakeApp`), som sedan syns i startmenyn
  (`AppInfo.Secret`). Changelogen avslöjar inte hur man hittar det.
- `MissionCatalog.Validate` + testerna i `MissionTests` kontrollerar att flaggan finns i en fil som spelaren kan läsa.
  Lägg till banans lösning i `EmbeddedMissions_CanBeSolvedInTheTerminal`.
- Allt som spelet gör är fiktivt (DotTech, dokumentations-IP:n enligt RFC 5737). Framställ alltid hackning som
  något man gör med tillstånd.

## Riktlinjer

- **Mobile-first:** designa för ~360–430 px bredd först, förbättra sedan för ≥768 px.
  Tryckytor minst 44×44 px, respektera `env(safe-area-inset-*)`, använd `100dvh`.
  På mobil visas max ett fönster åt gången (terminalen har en uppdragsremsa i stället); på desktop ett centrerat
  fönster, eller två sida vid sida (`ShellService.Split`, avdelaren i `wwwroot/js/split.js`).
- **Färger och mått** finns som CSS-variabler i `wwwroot/css/app.css` – använd dem i stället för hårdkodade värden.
  Komponentstilar läggs i `*.razor.css` (scoped CSS).
- **Font:** Ubuntu och Ubuntu Mono ligger i `wwwroot/fonts` (Ubuntu Font Licence – `LICENCE.txt` måste följa med). Bara
  latinska tecken i 400 och 700; använd `--font-sans`/`--font-mono`. Ubuntu Mono förstoras med `size-adjust` i `app.css`.
- **Teman:** ljust och mörkt i klassisk Linux-stil. Mörkt ligger i `:root`, ljust i `:root[data-theme="light"]` – en ny
  färg ska finnas i båda och ge minst 4,5:1 i kontrast mot text. `wwwroot/js/theme.js` sätter `data-theme` före första
  ritningen, utifrån `theme` i `hackdot.settings.v1` (`auto`/`light`/`dark`). Använd `--btn`/`--btn-primary` för knappar,
  `--field` för inmatning och kod, `--on-accent` för text på färg. Terminalens skärm är mörk i båda (`--term-*`).
  En ny app behöver `--app-{id}` i båda temana och `--icon-{id}` (den ifyllda ikonen, `AppIcon Filled`).
- **Spellogik hör hemma i `Hackdot.Core`** och ska ha tester. Blazor-komponenterna ska vara tunna.
- **Nya banor** läggs till som JSON i `src/Hackdot.Core/Data/Missions/` – ingen kodändring ska behövas för en ny bana.
- Terminalen och filutforskaren ska alltid visa **samma** virtuella filsystem, men har var sin `ShellSession`
  för den inloggade användaren (`GameService.CreateSession`) – `su` i terminalen påverkar inte filutforskaren.
- Verifiera att `dotnet build` och `dotnet test` går igenom innan du committar.
