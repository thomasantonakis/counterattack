# Follow a match against The Gaffer

The Gaffer is the CPU from the league. Choose **AI difficulty: The Gaffer** for a new single-player match. While it is
played, the game writes every move of both sides, and what The Gaffer weighed, to `LiveMatch/<start time>` in its data folder.

```bash
python3 Documentation/Setup/LiveMatch/serve.py
open -a "Google Chrome" http://127.0.0.1:48800/
```

The page follows the newest match. Type a comment to attach it to the action on screen, or click an earlier action first.
Comments are saved in `comments.json` next to the match. Only this computer can open the page.

`serve.py [port] [folder]` reads matches from another folder, for example those of `AgainstTheGaffer` in `TestResults/CpuMatches`.
