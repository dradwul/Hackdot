# Roadmap

What's planned for Hackdot, and ideas that might come later. Done work moves to [CHANGELOG.md](CHANGELOG.md).

## Decided – will be done

### Player data in a database (MSSQL)

Decided, but **not now**. Today everything a player does is saved in the browser (`localStorage`, and IndexedDB for the
wallpaper), so it is lost when the browser's data is cleared and doesn't follow the player to another device.

**The goal:** log in on any device and continue where you left off.

**Principles**

- `localStorage` stays as the local copy; the database is a synced copy of it. The game still works offline and
  without an account.
- The browser never talks to the database itself – that would give everyone its login. An API sits in between.
- Hackdot stores no passwords: players log in with an account they already have.

**Steps, in order** – each one is useful on its own:

1. **One place for storage.** Put all saving behind one interface (`GameService`, `SettingsService`, `NotesService`,
   `DesktopIconService` and dotSnake each call `localStorage` themselves today). Window sizes and the split stay on the
   device.
2. **Export and import.** Save everything to a file and load it on another device, from Settings.
3. **API and database.** ASP.NET Core with EF Core and SQL Server, sharing `Hackdot.Core`. Start with one row per player
   and kind of data (progress, settings, notes, icons): the JSON as it is saved today, a version and a time.
4. **Login** with GitHub, Google or Microsoft. The name on the login screen is only a text today, not an account.
5. **Sync.** Upload what the player already has the first time they log in. When two devices differ, merge the progress
   (a solved mission stays solved, with the best points) and let the latest change win for the rest. Never lose a note.
6. **Before release:** a privacy policy, a way to download and delete everything about yourself, and backups.

**To decide first**

- Where the API and the database run, and what it may cost. GitHub Pages only serves files, so the game can stay there
  but the API can't.
- What the accounts are for besides sync: leaderboards, classes, groups? Flags are part of the downloaded game, so a fair
  leaderboard needs the server to check the answers.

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

Today's 40 missions are roughly HackTheBox "Starting Point"/"Very Easy", with a few steps up. More of the same
level, then further up:

- **Easy**: hex decoding, hidden metadata (steganography light), world-readable backups.
- **Medium**: PATH hijacking of a SUID program, a cron wildcard trick, more shell escapes (`less`, `vim`, `awk`).
- **Hard / bonus**: the same ideas with no hints, across several machines of a network.

### Pentest tools to simulate

In order of usefulness: `nc` (netcat), `hydra` (password guessing against a fake login), `wget`, `scp`. (`file`, `strings`, `ps`, `find -exec`, `ping`, `nmap`, `ssh`,
`curl`, `john` and `gobuster` are in.) All against fictional DotTech machines (RFC 5737 addresses), always with permission in the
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
- **More for the Browser app**: more sites to explore, file uploads, and tricking a logged-in visitor into sending a form
  (CSRF). (Page source, logins, changing the address, SQL injection, cookies and cross-site scripting are in.)
- **Mission editor**: create your own missions in the app and share them with a link – for teachers and friends.
- **GitHub Releases** made automatically from this changelog.
