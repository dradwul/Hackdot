# Roadmap

What's planned for Hackdot, and ideas that might come later. Done work moves to [CHANGELOG.md](CHANGELOG.md).

## Decided – will be done

### Swedish

Hackdot will be available in **Swedish** as well as English. Until then, English only is fine.

The groundwork is in place: no hard-coded player texts, `.resx` files for the UI and the terminal, and
localizable texts (`{ "en": "…", "sv": "…" }`) in missions and guide topics. What's left:

- `SharedResource.sv.resx` (UI) and `TerminalResources.sv.resx` (terminal messages and help).
- Swedish texts in every mission and guide topic, and for ranks and achievements.
- A language picker in the start menu: the browser's language by default, the choice remembered.
- Never translated: commands and flags, file and folder names, `FLAG{…}`, passwords and Linux-style output.

### Sign in with your own name

The login screen comes first: the player types a name, which is remembered (`localStorage`) and used in mails,
the start menu and the employee badge. The Linux user in the terminal stays `player` (missions depend on it) –
the name is a display name.

### A tidier desktop

- **Icon order**, top to bottom: Files, dotNote, Mail, Mission, Terminal.
- **Help button**: a round `?` button floating in the bottom-right corner that opens the Guide (beside the
  current window on larger screens). The Guide leaves the icon list.
- **Movable icons** on a grid (drag, or long press on a phone). Positions are saved separately for phone and
  desktop layouts, so one never messes up the other; "Reset icons" in the right-click menu.
- **Phone**: bigger icons, at most 3 per row.
- **Start button** (`hack.` in the dock): equal margins on every side – a few px less above and below.

### Your own wallpaper

Right-click the desktop → "Change wallpaper…": pick an image from the device (a plain file picker, no
permissions needed). It is scaled down and kept in the browser (IndexedDB – `localStorage` is too small for
images), with "Reset wallpaper" to go back. Built-in wallpapers can come later as rank rewards.

### Resizable windows (desktop)

Drag the window's edges and corner to resize, between a minimum (about 360×320) and the size of the desktop.
The size is remembered per app; double-click the title bar to maximize. Phones keep full-screen windows.

### dotNote with several notes

A list of notes instead of one sheet: a quick "Scratch" note that is always there, plus one note per mission
(created when you save something during it), with rename and delete.

## Ideas – not decided yet

### More missions, at every level

Today's 19 missions are roughly HackTheBox "Starting Point"/"Very Easy". More of the same level, then a step up:

- **Easy**: `strings` and `file` on an unknown binary, `base64`/hex decoding, hidden metadata (steganography light),
  checking `ps`/processes, `.bash_history` leaks, world-readable backups.
- **Medium**: cracking a weak hash with a wordlist (`john`), PATH hijacking of a SUID program, a cron wildcard
  trick, finding a web login in `robots.txt` and page source, multi-step chains (user → admin → root).
- **Hard / bonus**: the same ideas with no hints and several machines – the "Network" feature below.

### Pentest tools to simulate

In order of usefulness: `nmap` (ports and services), `ssh`, `curl`/`wget`, `nc` (netcat), `john`/`hashcat`,
`hydra` (password guessing against a fake login), `gobuster` (hidden web folders), `strings`, `file`, `ps`.
All against fictional DotTech machines (RFC 5737 addresses), always with permission in the story.

### Google Play

The PWA can go to Google Play as a Trusted Web Activity without changing the app: package it with
PWABuilder/Bubblewrap, publish `/.well-known/assetlinks.json` (needs a custom domain or the site at the root of
the GitHub Pages domain), a Play developer account (one-time USD 25), a privacy policy and store listing.

### Rewards

- **Themes**: terminal colours (amber, retro green, light), wallpapers – unlocked by rank.
- **Bonus missions**: harder challenges without hints, unlocked by rank or achievements.
- **Fun commands**: easter eggs to unlock, like a `dotsay` mascot, `fortune` or a "matrix" screensaver.
- **Employee badge**: a DotTech ID card with name, rank and achievements – to show or share as an image.
- **Stars per mission**: 1–3 ★ – solved, without hints, with few commands.
- **Certificates**: a printable certificate per chapter.

### Bigger features

- **Attack & defend**: plant "footprints" in a red-team exercise, then find and clean them up as the blue team.
  Needs goals that check the system's state (not just a flag), and `rm`, `cp`, `mv` and a text editor.
- **Text editor app**: edit files comfortably on a phone (also needed for attack & defend).
- **Network**: several machines per mission, with `ping`, `ssh` and a simplified `nmap`.
- **Browser app**: fake websites to explore – page source, `robots.txt`, cookies, and the ideas behind web
  vulnerabilities.
- **Mission editor**: create your own missions in the app and share them with a link – for teachers and friends.
- **GitHub Releases** made automatically from this changelog.
