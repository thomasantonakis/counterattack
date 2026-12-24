# Tackle kit studio

From the repository root, run `node Tools/KitStudio/server.cjs` and open http://127.0.0.1:8765/ in a browser. Forward port 8765 in VS Code to share this read-only preview. Anyone who can reach the forwarded URL can download the two embedded illustrations and the kit names and colour settings.

The server checks Assets/Resources/Kits/kit-picker-v1-11-supported.json on each poll. Save #RRGGBB values to update the visible page. Manual overrides persist until Reset or a kit selection change. Broken JSON or malformed colours leave the last valid preview in place. The server never writes to the catalogue.

Build/KitStudy.html is an offline snapshot produced at startup. Use the HTTP address for live changes. Restart the server after changing the template, original artwork or the three hairstyles traced in TackleHair.cs.
