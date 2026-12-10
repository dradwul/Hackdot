# Roadmap

What's planned for Hackdot, and ideas that might come later. Done work moves to [CHANGELOG.md](CHANGELOG.md).

## Decided – will be done

### Network (next up)

Several machines per mission: `ping`, `ssh` and a simplified `nmap` (ports and services), then `curl` against
fake web servers. It opens the door to real Medium/Hard missions, closer to HackTheBox.

## On hold

### Swedish

Hackdot will be available in **Swedish** as well as English – but it is on hold for now; English only is fine.

The groundwork is in place: no hard-coded player texts, `.resx` files for the UI and the terminal, and
localizable texts (`{ "en": "…", "sv": "…" }`) in missions and guide topics. What's left:

- `SharedResource.sv.resx` (UI) and `TerminalResources.sv.resx` (terminal messages and help).
- Swedish texts in every mission and guide topic, and for ranks and achievements.
- A language picker in the start menu: the browser's language by default, the choice remembered.
- Never translated: commands and flags, file and folder names, `FLAG{…}`, passwords and Linux-style output.

## Ideas – not decided yet

### More missions, at every level

Today's 26 missions are roughly HackTheBox "Starting Point"/"Very Easy", with a few steps up. More of the same
level, then further up:

- **Easy**: hex decoding, hidden metadata (steganography light), world-readable backups.
- **Medium**: cracking a weak hash with a wordlist (`john`), PATH hijacking of a SUID program, a cron wildcard
  trick, finding a web login in `robots.txt` and page source, multi-step chains (user → admin → root), more
  shell escapes (`less`, `vim`, `awk`).
- **Hard / bonus**: the same ideas with no hints and several machines – the "Network" feature above.

### Pentest tools to simulate

In order of usefulness: `nmap` (ports and services), `ssh`, `curl`/`wget`, `nc` (netcat), `john`/`hashcat`,
`hydra` (password guessing against a fake login), `gobuster` (hidden web folders). (`file`, `strings`, `ps` and
`find -exec` are in.) All against fictional DotTech machines (RFC 5737 addresses), always with permission in the
story.

### Google Play

The PWA can go to Google Play as a Trusted Web Activity without changing the app: package it with
PWABuilder/Bubblewrap, publish `/.well-known/assetlinks.json` (needs a custom domain or the site at the root of
the GitHub Pages domain), a Play developer account (one-time USD 25), a privacy policy and store listing.

### Rewards

- **Themes**: terminal colours (amber, retro green, light), wallpapers – unlocked by rank.
- **Bonus missions**: harder challenges without hints, unlocked by rank or achievements.
- **Fun commands**: easter eggs to unlock, like a `dotsay` mascot, `fortune` or a "matrix" screensaver.
- **Hidden mini-game**: a little snake game where `hack` is the head and grows by eating dots (`hack• • • •`,
  sized to match). Found hidden – e.g. a secret command, a hidden file or a bonus mission – rather than on the desktop.
- **Employee badge**: a DotTech ID card with name, rank and achievements – to show or share as an image.
- **Stars per mission**: 1–3 ★ – solved, without hints, with few commands.
- **Certificates**: a printable certificate per chapter.

### Bigger features

- **Attack & defend**: plant "footprints" in a red-team exercise, then find and clean them up as the blue team.
  Needs goals that check the system's state (not just a flag), and `rm`, `cp`, `mv` and a text editor.
- **Text editor app**: edit files comfortably on a phone (also needed for attack & defend).
- **Browser app**: fake websites to explore – page source, `robots.txt`, cookies, and the ideas behind web
  vulnerabilities.
- **Mission editor**: create your own missions in the app and share them with a link – for teachers and friends.
- **GitHub Releases** made automatically from this changelog.
