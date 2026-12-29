# hack.

**Hackdot** is a pocket-sized, educational hacking game. You get a simulated desktop OS – *DotOS* – on your phone
and solve Capture The Flag–style missions: hunt for flags (`FLAG{...}`) by clicking around in the file explorer
or by using real commands like `ls -la`, `cat` and `grep` in the terminal.

Made for all ages and skill levels. Stuck? There's a three-step hint system.

## Getting started

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```bash
dotnet watch --project src/Hackdot
```

Open <http://localhost:5282>. For a mobile view, open the developer tools (F12) and toggle device mode
(Ctrl+Shift+M in Chrome/Edge).

```bash
dotnet test
```

## Publishing

Every push to `main` is tested and published to GitHub Pages by `.github/workflows/deploy.yml`.
One-time setup in the GitHub repository: **Settings → Pages → Source: GitHub Actions**.
The site then lives at `https://<user>.github.io/<repo>/` and can be installed as an app (PWA) that also
works offline. `index.html` uses a relative `<base href="./">`, so no path needs to be configured.

## Tech

- Blazor WebAssembly Standalone (.NET 10) as a PWA – installable and works offline
- `Hackdot.Core` – game engine in plain C# (virtual file system, command interpreter, missions) with xUnit tests
- Lightweight custom CSS – no external UI libraries
- English by default, resx-based localization so more languages (Swedish first) can be added

## Status

What's new in each version: [CHANGELOG.md](CHANGELOG.md). What's planned: [ROADMAP.md](ROADMAP.md).

- [x] Foundation: project structure, PWA, DotOS shell (desktop, windows, dock, start menu)
- [x] Localization infrastructure
- [x] Virtual file system defined in JSON (users, owners, permissions)
- [x] Terminal with command interpreter, pipes, Tab completion and shortcut buttons (ls, cd, cat, head, tail, less, grep, find,
      wc, sort, uniq, cut, echo, base64, tar, chmod, touch, date, sleep, su, sudo, bash, export, history, …), set-user-ID programs,
      redirection (`>`, `>>`, `2>`, `2>&1`), runnable scripts and a clock that runs cron jobs
- [x] File explorer with "show hidden files", permissions and the matching terminal command
- [x] Mission app with flag submission, three-step hints, score and saved progress
- [x] Up to three stars per mission, and "Play again" to go for more
- [x] Ranks (Intern → Chief Security Officer) and 15 achievements, with a notice when you earn one
- [x] Mail app: every mission arrives as a mail from DotTech, with a reply when it is solved – and simulated
      phishing mails to spot and report
- [x] Technique cards: one per mission – the technique, where it shows up in the real world, how to defend, MITRE ATT&CK
- [x] A guided tutorial for first-timers, then nine missions: plain-text passwords, hidden files, log searching, su with a found password,
      counting a brute-force attack, decoding base64, following an attacker's shell history,
      abusing a sudo wildcard, and a final multi-step chain to root
- [x] Chapter 2, four more missions: leftover backup files, chmod and file ownership, a leaky cron job,
      and a set-user-ID program that runs as root
- [x] Chapter 3, two more missions: a root cron script anyone can edit, and a chain through another
      user's scheduled job and sudo rules
- [x] Chapter 4, three more missions: a phishing site, password spraying, and finding an attacker's back door
- [x] Chapter 5, four more missions: sudo -l and sudo -u, looking inside an unknown program (file, strings), and a
  disguised file
- [x] Chapter 6, three more missions: a cryptominer found with ps, a sudo shell escape through find -exec, and
  following sudo's logs as the blue team; wildcards (*, ?) in the terminal
- [x] Chapters 7–12: networks, password cracking, web sites, SQL injection, cookies and cross-site scripting, and three more
  ways from user to root (a pager in a sudo rule, PATH hijacking, wildcard injection)
- [x] Version number and a link to the changelog at the bottom of the desktop
- [x] Guide app: concepts, command reference built from the terminal, and technique cards
- [x] dotNote: a notebook app – the Terminal and Mail can save things to it
- [x] Two windows side by side on larger screens, and a mission strip in the terminal on phones
- [x] Login screen, log out, su/exit with hidden password prompts
