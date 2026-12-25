const fs = require('fs');
const http = require('http');
const path = require('path');
const root = path.resolve(__dirname, '../..');
const read = file => fs.readFileSync(path.join(root, file), 'utf8');
const defaults = path.join(root, 'Assets/Resources/Kits/kit-picker-v1-11-supported.json');
const families = ['Plain','singleStriped','Sleeved','VerticalStripes','HorizontalStripes','Roma'];

function catalogue(file) {
    const data = JSON.parse(fs.readFileSync(file, 'utf8').replace(/^\uFEFF/, ''));
    const output = Object.create(null);
    const present = new Set();
    for (const [id, kit] of Object.entries(data)) {
        const {pattern, config} = kit;
        if (!families.includes(pattern) || !config?.bodyColor) throw Error('Invalid kit');
        present.add(pattern);
        const colors = {};
        for (const [key, value] of Object.entries(config)) {
            if (key.endsWith('Color')) {
                const color = String(value).trim();
                if (!/^#[a-f0-9]{6}$/i.test(color)) throw Error('Invalid colour');
                colors[key] = color;
            } else if (['stripeWidth','stripeRotation'].includes(key) && typeof value === 'number') {
                colors[key] = value;
            }
        }
        output[id] = {pattern, config:colors};
    }
    if (present.size !== families.length) throw Error('Incomplete catalogue');
    return JSON.stringify(output).replace(/</g, '\\u003c');
}

function page(snapshot) {
    const png = name => fs.readFileSync(path.join(root, 'Assets/Resources/TackleArt', name+'.png')).toString('base64');
    // Reuse the traced curves from the Edit Mode preview.
    const source = read('Assets/Editor/TackleKits/TackleHair.cs');
    const paths = {};
    for (const [key, marker] of Object.entries({ShortStraight:'// Tapered', Medium:'// Layers', Long:'// The ponytail'})) {
        const group = source.split(marker)[1].split('\n        }')[0];
        paths[key] = Array.from(group.matchAll(/Layer\(([.0-9]+)f,([^;]+)\);/g),
            m => [Number(m[1]), ...m[2].split(',').map(Number)]);
        if (!paths[key].length) throw Error('Missing hair paths');
    }
    return read('Tools/KitStudio/studio.html').replace('KITS', () => snapshot)
        .replace('HAIR_PATHS',JSON.stringify(paths)).replace('BASE',png('White')).replace('TRIM',png('Trim'));
}

function serve(file = defaults, port = 8765) {
    let last = catalogue(file), html = page(last), version = 1;
    return http.createServer((req,res) => {
        res.setHeader('Cache-Control','no-store');
        res.setHeader('X-Content-Type-Options','nosniff');
        if (req.method !== 'GET' || !['/', '/kits.json'].includes(req.url)) return res.writeHead(404).end();
        try {
            const current = catalogue(file);
            if (current !== last) {
                html = page(current);
                last = current;
                version++;
            }
        } catch {
            if (req.url !== '/') return res.writeHead(503).end();
        }
        if (req.url === '/') return res.writeHead(200, {'Content-Type':'text/html; charset=utf-8'}).end(html);
        const etag = '"' + process.pid + '-' + version + '"';
        res.setHeader('ETag',etag);
        if (req.headers['if-none-match'] === etag) return res.writeHead(304).end();
        res.writeHead(200, {'Content-Type':'application/json'}).end(last);
    }).listen(port,'127.0.0.1');
}
if (require.main === module) {
    fs.mkdirSync(path.join(root,'Build'),{recursive:true});
    fs.writeFileSync(path.join(root,'Build/KitStudy.html'),page(catalogue(defaults)));
    serve();
}
module.exports = {serve};
