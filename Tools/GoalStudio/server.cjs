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
                const color = String(value).trim().replace(/^#+/, '#');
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

const art = {Plain:'plain',singleStriped:'singleStriped',Sleeved:'sleeved',
    VerticalStripes:'vertical stripes',HorizontalStripes:'horizontal',Roma:'roma'};
const folder = path.join(root,'Assets/Art/UI/MatchEvents/Goals');
const routes = new Map(Object.entries(art).map(([pattern,name]) =>
    ['/'+pattern+'.png',path.join(folder,name+'.png')]));

http.createServer((req,res) => {
    res.setHeader('Cache-Control','no-store');
    res.setHeader('X-Content-Type-Options','nosniff');
    if (req.method !== 'GET') return res.writeHead(405).end();
    try {
        if (req.url === '/') {
            const html = read('Tools/GoalStudio/index.html');
            return res.writeHead(200,{'Content-Type':'text/html; charset=utf-8'}).end(html);
        }
        if (req.url === '/kits.json') {
            const json = catalogue(defaults);
            return res.writeHead(200,{'Content-Type':'application/json'}).end(json);
        }
        if (routes.has(req.url)) {
            const png = fs.readFileSync(routes.get(req.url));
            return res.writeHead(200,{'Content-Type':'image/png'}).end(png);
        }
        res.writeHead(404).end();
    } catch { res.writeHead(503).end(); }
}).listen(Number(process.env.PORT || 8765),'127.0.0.1');
