# Roadmap

What's planned for Hackdot, and ideas that might come later. Done work moves to [CHANGELOG.md](CHANGELOG.md).

## Decided – will be done

Nothing right now – see the ideas below.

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

Today's 34 missions are roughly HackTheBox "Starting Point"/"Very Easy", with a few steps up. More of the same
level, then further up:

- **Easy**: hex decoding, hidden metadata (steganography light), world-readable backups.
- **Medium**: PATH hijacking of a SUID program, a cron wildcard
  trick, fooling a login with SQL injection (next step for the Browser app), more
  shell escapes (`less`, `vim`, `awk`).
- **Hard / bonus**: the same ideas with no hints, across several machines of a network.

### Pentest tools to simulate

In order of usefulness: `nc` (netcat), `hydra` (password guessing against a fake login),
`gobuster` (hidden web folders), `wget`, `scp`. (`file`, `strings`, `ps`, `find -exec`, `ping`, `nmap`, `ssh`,
`curl` and `john` are in.) All against fictional DotTech machines (RFC 5737 addresses), always with permission in the
story.

### Google Play

The PWA can go to Google Play as a Trusted Web Activity without changing the app: package it with
PWABuilder/Bubblewrap, publish `/.well-known/assetlinks.json` (needs a custom domain or the site at the root of
the GitHub Pages domain), a Play developer account (one-time USD 25), a privacy policy and store listing.

### Rewards

- **More themes**: terminal colours (amber, retro green), wallpapers – unlocked by rank. (Light and dark are in.)
- **Bonus missions**: harder challenges without hints, unlocked by rank or achievements.
- **Fun commands**: easter eggs to unlock, like a `dotsay` mascot, `fortune` or a "matrix" screensaver.
- **Employee badge**: a DotTech ID card with name, rank and achievements – to show or share as an image.
- **Stars per mission**: 1–3 ★ – solved, without hints, with few commands.
- **Certificates**: a printable certificate per chapter.

### Bigger features

- **Attack & defend**: plant "footprints" in a red-team exercise, then find and clean them up as the blue team.
  Needs goals that check the system's state (not just a flag), and `rm`, `cp`, `mv` and a text editor.
- **Text editor app**: edit files comfortably on a phone (also needed for attack & defend).
- **More for the Browser app**: SQL injection, cookies, and more sites to explore. (Page source, logins and changing
  the address are in.)
- **Mission editor**: create your own missions in the app and share them with a link – for teachers and friends.
- **GitHub Releases** made automatically from this changelog.
