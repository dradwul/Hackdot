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

### Your own wallpaper

Right-click the desktop → "Change wallpaper…": pick an image from the device (a plain file picker, no
permissions needed). It is scaled down and kept in the browser (IndexedDB – `localStorage` is too small for
images), with "Reset wallpaper" to go back. Built-in wallpapers can come later as rank rewards.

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

### A sudo ladder

`sudo` is already in three missions (A Little Too Generous, Inside Job, Night Shift), but the first one jumps
straight to a wildcard trick. Steps before and after it:

1. **Intro (easy)**: `sudo -l` to see what you may run, then `sudo cat` a file you are allowed to read – what
   sudo is, that you type your own password, and that every use is logged.
2. **`sudo -u` (easy)**: run something as another ordinary user, not root.
3. **Shell escape (medium)**: sudo rights on `find`, `less` or `vim`, which can start a shell (`find … -exec`) –
   the classic GTFOBins idea. Needs those programs simulated.
4. **Blue team**: find in the log who ran what with sudo, and point out the dangerous rule in `/etc/sudoers`.

Steps 1–2 work with today's terminal; step 3 needs new simulation.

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
