# Changelog

What's new in each version of Hackdot. The version number is shown at the bottom of the desktop.

Versions follow [semantic versioning](https://semver.org/): a new **minor** version (1.**4**.0) adds missions or
features, a **patch** version (1.4.**1**) only fixes things.

## 1.34.0 – 2026-12-29

- **Stars**: every mission now gives up to three. One for solving it, a second for doing it without hints, and a third for
  doing it with few commands – or, in the missions you play in the Browser, without sending in a wrong flag. The Mission
  app shows what each star takes and counts your commands as you go. `help`, `clear` and `history` are free.
- **Play again**: start any solved mission over on a fresh machine to go for more stars. You never lose stars or points, but
  you do have to find the flag again.
- Missions you had already solved get one or two stars right away, depending on whether you used hints.
- The score at the top of the Mission app now has a trophy, so it isn't mixed up with the stars.

## 1.33.0 – 2026-12-29

- **From user to root – chapter 12**: three new missions. *Just Reading* (the tidiest sudo rule at DotTech), *First Match
  Wins* (a program that trusts a name) and *Wild Card* – a **Hard** one, where a file's name isn't just a name.
- **New in the terminal**: `less`, `tar`, `bash` and `export`. Variables like `$PATH` and `$HOME` work, and your own scripts
  can be found through `PATH`.
- A new rank, **Principal Architect**, between Security Architect and Head of Security. The two ranks above it now need more
  points.
- Two new Guide topics, *PATH: where commands come from* and *Wildcards*, and three new technique cards.

## 1.32.0 – 2026-12-28

- **Backup**: save everything – missions, points, mails, notes and settings – to a file, and load it on another device or
  after clearing the browser. You find it in Settings. Before anything is replaced you see what the file holds next to what
  you have, and a damaged file never changes anything.

## 1.31.0 – 2026-12-25

- **Cookies and scripts – chapter 11**: three new missions. *Coffee and Cookies* (a coffee machine that believes whatever
  you say), *The Guest Book* (a greeting that isn't just words) and *Borrowed Session* – a **Hard** one, past a filter
  and into somebody else's login.
- **The Browser** has a **Cookies** tab where you can see and change what a site has saved, and a console that shows what
  the scripts on a page do. All scripts are only acted out – nothing ever runs for real.
- Two new Guide topics, *Cookies and sessions* and *Cross-site scripting*, and three new technique cards.

## 1.30.0 – 2026-12-25

- **A new font**: Hackdot now uses Ubuntu, with Ubuntu Mono in the terminal. The game looks the same on every device, more
  text fits on a phone, and it works offline too.

## 1.29.0 – 2026-12-25

- **Tools at a glance**: a new tab in the Guide shows every tool in the game, grouped by what you use it for in a security
  test – with what it's called in the real world, and which missions use it.

## 1.28.0 – 2026-12-25

- **SQL injection – chapter 10**: three new missions. *Any Password Will Do* (a login that asks its database the wrong
  way), *The Talkative Search Box* (a phone directory that knows more than phone numbers) and *The Door Nobody Listed*
  – a **Hard** one, from a forgotten page to a login on the server.
- **A new command**: `gobuster` finds pages on a web site that nobody links to.
- A new Guide topic, *Databases and SQL injection*, and three new technique cards.
- The next promotion, **Security Architect**, is now within reach.

## 1.27.1 – 2026-12-23

- The app icon matches the new look: warm brown with an orange dot. If you have installed Hackdot, it can take a while
  before your device shows the new icon.

## 1.27.0 – 2026-12-22

- **A new, classic look**: DotOS now looks like a Linux desktop from the good old days – real title bars, raised
  buttons, a solid panel and coloured icons.
- **Light and dark**: choose *Light*, *Dark* or *Same as device* under **Theme** in Settings. The terminal stays dark
  in both, as it should.

## 1.26.0 – 2026-12-22

- **A web browser**: a new app on your desktop. Visit the web sites in your mission, log in, follow links – and tap
  **Source** to see what the server really sent, comments included.
- **Web sites – chapter 9**: two new missions about DotTech's new staff portal. *Behind the Page* (the login page
  says more than it shows) and *Someone Else's Payslip* (what happens if you change a number in the address?).
- A new Guide topic, *Web pages and what's behind them*, and two new technique cards.
- `curl -i` shows where a page sends you on.

## 1.25.0 – 2026-12-22

- **Cracking passwords – chapter 8**: three new missions. *Hash Browns* (the lunch app leaked its hashed
  passwords), *One Key, Many Doors* (does a password from a hacked forum still work somewhere?) and *Chain
  Reaction* – the first **Hard** mission: from a web page to root, across two machines.
- **Two new commands**: `john` (guess the passwords behind hashes, with a wordlist and `--rules`) and
  `sha256sum` (calculate a hash yourself).
- A new Guide topic, *Hashes and password cracking*, and three new technique cards.
- The next promotion, **Red Team Lead**, is now within reach.
- **Tab knows machines**: after `ssh`, `ping`, `nmap` and `curl`, Tab completes the machines you have found.
- *Read Vera's mail* and mail notices now open that very mail instead of the inbox.
- Fixed: stressed words in mission texts showed their asterisks instead of italics.

## 1.24.0 – 2026-12-14

- **Promotions**: a new rank now gets a proper moment – a card in the middle of the screen with your new title,
  what it means and how far up the career ladder you are, plus a mail from Vera.
- **A longer career ladder**: nine ranks, from Intern to Chief Security Officer, with new titles like *Security
  Consultant* and *Head of Security*. Today's missions take you to Senior Pentester – the ranks above are waiting
  for new chapters. Your rank is recalculated from your points, so it may be lower than before.

## 1.23.0 – 2026-12-14

- **Networks – chapter 7**: you can now reach other machines. Three new missions in the DotTech lab network:
  *Anyone Home?* (scan the network and find the machine nobody remembers), *Door Number 22* (log in to it
  with a password from an old wiki) and *Dear Robots* (read a web server that "isn't public yet").
- **Four new commands**: `ping` (is a machine there?), `nmap` (which machines and ports are open, and what runs
  on them), `ssh` (log in to another machine – the prompt shows where you are, `exit` brings you back) and
  `curl` (fetch a web page and see its source).
- A new Guide topic, *Networks, ports and services*, and three new technique cards.

## 1.22.0 – 2026-12-14

- **A more real terminal**: you now type on the last line of the output, after the full prompt
  (`user@training-lab:~$`) – just like on a real Linux computer. No input box, a slim cursor, and clicking the
  screen puts the cursor back. The Tab and command buttons are still there, and an empty line says what to try.
- On a phone the run button sits at the end of the line, and a long prompt lets you type on the line below.

## 1.21.0 – 2026-12-10

- **A secret**: DotOS now hides a little game. It isn't on the desktop, and it isn't in `help`… but curious
  explorers of the file system might find a clue. Once found, it stays in your start menu.

## 1.20.1 – 2026-12-10

- Security update: the app's building blocks (Blazor) are updated to the latest .NET 10 patch, which fixes a
  known vulnerability in one of them. Nothing changes in the game.

## 1.20.0 – 2026-12-10

- **Chapter 6 – three new missions**: *Who's Running That?* (find what's eating the server), *Escape Hatch*
  (a "harmless" sudo rule on find) and *Paper Trail* (the blue-team side: follow sudo's logs to the culprit).
- **Wildcards in the terminal**: `*` and `?` work like in a real shell – `file *.jpg`, `cat logs/*`. Put a
  pattern in quotes to keep it as it is (`find / -name '*.txt'`).
- **New in the terminal**: `ps` lists running programs (`ps aux` for everyone's), and `find` can now run a
  command for every match with `-exec … {} \;` and stop early with `-quit`.
- Three new technique cards to collect.

## 1.19.0 – 2026-12-05

- **Chapter 5 – four new missions**: *Ask First* (what does sudo let you do?), *On Behalf Of* (run a command as
  someone else), *Strings Attached* (look inside an unknown program without running it) and *Not What It Seems*
  (a holiday photo that is no photo).
- **New terminal commands**: `file` tells you what a file really is, `strings` finds the readable text inside a
  program, and `sudo -u <user>` runs a command as another user.
- Three new technique cards to collect.

## 1.18.0 – 2026-12-05

- **Your own wallpaper**: right-click the desktop (or open Settings) and choose "Change wallpaper…" to use a
  photo or any image from your device. It is only kept in this browser and never leaves your device. "Back to the
  default wallpaper" undoes it.

## 1.17.0 – 2026-12-05

- **Several notes in dotNote**: a tab for each note. **Scratch** is always there for quick notes, and **+**
  makes a new one. "Save to dotNote" in the Terminal and in Mail now goes to a note for the mission you are on,
  so each job keeps its own findings. Rename or delete any note but Scratch. Your old notes are in Scratch.

## 1.16.0 – 2026-11-30

- **Resizable windows**: on a computer or tablet, drag a window's edge or corner to make it bigger or smaller.
  Every app remembers its own size. Double-click the title bar to make a window as big as the desktop – and
  again to go back.

## 1.15.0 – 2026-11-27

- **A quick tour**: new players get a two-step tour after signing in – what each app on the desktop is for, and
  what's in the start menu – ending in the first mission. "Open Terminal" glows until you have tried it.
- **Tips the first time**: every app shows a short "How to use" card the first time you open it, and apps you
  haven't tried yet have a small dot. The **ⓘ** in a window's title bar shows the card again any time.
- **Settings**: a new gear in the start menu. Turn tips on or off, see the tour again, hide the terminal's
  command buttons or the mission strip, reduce animations, change your name – or start over.

## 1.14.0 – 2026-11-27

- **Your own name**: DotOS now asks what to call you when you start. Your colleagues at DotTech use it in their
  mails, and it shows in the start menu and on the login screen. Log out and choose "Change name" to change it.
  In the terminal your username stays the same.

## 1.13.0 – 2026-11-27

- **Arrange your desktop**: drag the icons to any spot on the desktop – with the mouse or a finger. Your phone
  and your computer each remember their own layout. Right-click the desktop and choose "Put icons back in order"
  to start over.
- **Help button**: the round `?` in the bottom-right corner opens the Guide – next to the window you are using on
  a bigger screen.
- **Bigger icons on phones**, three per row, in a new order: Files, dotNote, Mail, Mission, Terminal.
- The `hack.` start button now sits evenly in the dock.

## 1.12.0 – 2026-11-27

- **Right-click menu**: DotOS has its own menu now. Right-click (or long press on a phone) the desktop, an app
  icon, a window, the dock, the terminal, a file or a mail – to open apps, put windows side by side, copy text, a
  path or an address, save to dotNote and more. Text fields keep the browser's menu, so copy and paste work as
  usual.

## 1.11.0 – 2026-11-27

- **Side by side**: on a computer or tablet, the new button in a window's title bar puts two apps next to each
  other – for example the Mission on the left and the Terminal on the right. Drag the line between them to
  resize (double-click it for half and half), and tap a window to focus it. "Open Terminal" from a mission now
  opens it next to the mission.
- **Mission strip**: on a phone, the top of the Terminal shows the current mission. Tap it to see the goal and the
  hints you have unlocked – no need to switch apps.

## 1.10.0 – 2026-11-27

- **dotNote**: your notes have their own app on the desktop now, instead of a tab in the Guide. Notes you
  already wrote come along.
- **Save to dotNote**: a button in the Terminal saves the last command and its output, and one in Mail saves the
  sender, address and subject – plus where the link really goes, if you checked it.

## 1.9.0 – 2026-11-27

**Chapter 4** – an attack from the first mail to the back door:

- **The Hook** – someone clicked a phishing link. Follow the mail to the fake site and see what it caught.
- **Spray and Pray** – one password tried on many accounts. Find the one it opened.
- **Uninvited** – on the blue team: find how the attacker planned to get back in.

**Phishing in your inbox**:

- Now and then a fake mail lands among the real ones – pretending to be IT, HR, or even Vera. Check the sender
  address, check where links really go, and tap **Report phishing** (+50–100 points). Fall for it, and you'll see
  what gave it away.
- Every mail now shows the sender's address, and real mails can have links too – so nothing gives a fake away
  except the details.
- Vera's welcome mail warns about phishing, and there's a new guide topic: *Spotting phishing mails*.
- New achievements: *Phish Finder* and *Unphishable*. New technique cards: *Phishing*, *Password spraying* and
  *Persistence*.

## 1.8.0 – 2026-11-19

- **Mail**: a new app in DotOS. Your missions now arrive as mails from the people at DotTech – Vera, the Head of
  Security, Jonas from IT, Max the intern and more – and they write back when you've solved them. 32 mails tell
  the story of all 16 missions.
- An unread count on the Mail icon, a notice when new mail arrives, and a button in each job mail that opens the
  mission.
- Notices go a little faster when several arrive at once.
- If you have played before, the mails for what you've already done are in your inbox, marked as read.

## 1.7.0 – 2026-11-19

- **Technique cards**: every mission now teaches a technique that real attackers and defenders use – and solving
  it adds a card to your collection. Each card explains the technique, where it shows up in the real world and
  how to defend against it, with a link to MITRE ATT&CK. Find them in the new **Cards** tab in the Guide.
- The debrief shows the card you just collected, and a notice pops up too.
- The Guide's tabs have the same underlined look as the Mission app.

## 1.6.1 – 2026-11-19

- A sharper, tighter look: smaller corner radii instead of round "pill" buttons, flat surfaces without glows,
  less empty space, underlined tabs, a slimmer dock and monospace headings – more like a real tool.

## 1.6.0 – 2026-11-19

- **Ranks**: your points now earn you a title – from Intern all the way to Chief Security Officer. Your rank is
  shown in the start menu.
- **Achievements**: 15 badges to earn, like *I Am Root*, *Pipe Dream*, *Ghost* and one secret one. Tap your score
  (★) in the Mission app to see your rank, how far it is to the next one, and every achievement.
- A notice pops up when you earn an achievement or a new rank.
- If you have played before, the achievements you have already earned are waiting for you.

## 1.5.0 – 2026-11-19

**Chapter 3** – two new missions:

- **Tick Tock** – root runs a cleanup script every minute, and anyone can edit it.
- **Night Shift** – make the backup account tell you what it may do, then use it.

In the terminal:

- `>` and `>>` write a command's output to a file; `2>` sends error messages to a file and `2>&1` sends them
  wherever the output goes.
- The computer has a clock: it moves on a minute with every command. New commands `date` and `sleep`
  (`sleep 60`, `sleep 5m`).
- Cron jobs in `/etc/crontab` really run when their time comes – as their user.
- Scripts can be run, e.g. `./script.sh` (they need `x` permission).
- New command `touch` creates an empty file.
- New guide topic: writing to files.

## 1.4.1 – 2026-11-19

- On phones, the "new version" banner now appears at the top, so it no longer covers the terminal's input.
- `history` no longer remembers the space that Tab completion leaves at the end of a command.
- If you were already past the tutorial when it was added, it is marked as optional in the mission list.

## 1.4.0 – 2026-11-18

- The version number is shown at the bottom of the desktop, with a link to this changelog.

## 1.3.0 – 2026-11-18

**Chapter 2** – four new missions:

- **Leftovers** – a locked config file, and a forgotten backup copy that isn't.
- **Locked Out** – everyone is locked out of their own files. What can the owner always do?
- **Clockwork** – follow root's scheduled jobs to where the secrets end up.
- **Set User ID** – find the one program that runs as root for everyone.

In the terminal:

- New command `chmod` – with numbers (`600`) or letters (`u+r`, `go-w`).
- Set-user-ID programs run as their owner, and show as `s` in `ls -l`.
- `find -perm` searches by permissions, e.g. `find / -perm -4000`.
- `2>/dev/null` hides error messages like "Permission denied".
- Commands can be run by their program path, e.g. `/usr/bin/base64`.
- New guide topics: leftover files, scheduled tasks (cron) and set-user-ID programs.

## 1.2.0 – 2026-11-18

- New tutorial mission, **First Steps**, for players who have never used a terminal.
- The simulated computer is now called **DotOS**, and the company you work for **DotTech**.
- The start menu logo slowly shifts between "hackdot" and "hack.".

## 1.1.0 – 2026-11-18

- **Tab completion** in the terminal: a Tab button (and the Tab key) finishes commands, file and folder names,
  and shows the choices when several match.
- A ↓ button next to ↑ to step through earlier commands.
- **Install as app** on the desktop and in the start menu – with instructions on iPhone and iPad.
- A banner tells you when a new version is ready, so the installed app never gets stuck on an old one.

## 1.0.0 – 2026-11-18

- Hackdot is online at [dradwul.github.io/Hackdot](https://dradwul.github.io/Hackdot/) and can be installed as an
  app that also works offline.

## 0.2.0 – 2026-11-17

- **Files** app: browse the same computer as the terminal, with hidden files and permissions.
- **Guide** app: lessons, a command reference and your own notes.
- Login screen and log out, `su` and `exit`, and `sudo` with real sudo rules.
- Text commands: `head`, `tail`, `wc`, `sort`, `uniq`, `cut`, `echo`, `base64` and `history`.
- "Did you mean …?" when a path only has the wrong upper/lower case.
- Missions 4–9: Behind Closed Doors, Who Keeps Knocking?, Encoded, Not Encrypted, Footprints,
  A Little Too Generous and Inside Job.

## 0.1.0 – 2026-11-16

- The first version: the DotOS desktop, a virtual file system and a terminal with `ls`, `cd`, `cat`, `grep`,
  `find` and pipes.
- **Mission** app with flags, three-step hints, points and saved progress.
- Missions 1–3: The Sloppy Intern, Hidden in the Shadows and Needle in the Log Stack.
