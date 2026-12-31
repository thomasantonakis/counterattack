# Follow a match against a CPU manager

Mike Bassett is the CPU from the league, called The Gaffer before. Ted Lasso is the version after him, on trial. Choose either under **AI difficulty** for a new single-player match. While it is
played, the game writes every move of both sides, and what the CPU weighed, to `LiveMatch/<start time>` in its data folder.

```bash
python3 Documentation/Setup/LiveMatch/serve.py
open -a "Google Chrome" http://127.0.0.1:48800/
```

The page follows the newest match. Choose another one at the top, listed under Ted Lasso and Mike Bassett. When a new match
kicks off, the page goes to it by itself, after a comment you are still writing. A saved match that is loaded again is a new match in the list. Type a comment to attach it to the action on screen, or click an earlier action first.
Comments are saved in `comments.json` next to the match. Only this computer can open the page.

`serve.py [port] [folder]` reads matches from another folder, for example those of `AgainstTheGaffer` in `TestResults/CpuMatches`.

## All recorded matches on one page

```bash
python3 Documentation/Setup/LiveMatch/serve_review.py 48791 TestResults/CpuMatches
```

Open http://127.0.0.1:48791/ and choose the league at the top. A comment is saved next to the league, in `marks.json`, and the page
stays on the same match and action. The page refreshes itself when `Assets/Resources/CpuLeague/viewer.html` changes.
