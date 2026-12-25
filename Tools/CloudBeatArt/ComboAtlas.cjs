// Run with Node and @napi-rs/canvas 0.1.100. Only the resulting PNG ships with the game.
// Coordinates match CloudComboFlash in the HUD. All artwork is drawn at twice its design size.
const { createCanvas, GlobalFonts } = require('@napi-rs/canvas');
const fs = require('node:fs');
const path = require('node:path');
const dir = path.join(__dirname, '../../CloudBeat/Assets/Resources/CloudBeat');
if (!GlobalFonts.registerFromPath(path.join(dir, 'Nunito.ttf'), 'GameFace')) throw Error('Missing Nunito');
const atlas = createCanvas(768, 1600);
const g = atlas.getContext('2d');
g.scale(2, 2);

const palette = [
    ['#ffffff','#fff692','#ffd716','#ff8a10','#ed5530','#ab2354','#512269'],
    ['#ffffff','#a0fff3','#35f3d9','#00b9d1','#008bb9','#225099','#252454'],
    ['#ffffff','#ffdee4','#ff83a6','#f5427b','#db2158','#91285c','#442555'],
];

function candy(str, x, y, size, scheme, slant = -.10) {
    const pal = palette[scheme];
    g.save();
    g.translate(x, y);
    g.transform(1, 0, slant, 1, 0, 0);
    g.lineJoin = g.lineCap = 'round';
    g.font = '900 ' + size + 'px GameFace';
    g.textAlign = 'center';
    const baseline = size * .355;
    function rim(width, offset, color) {
        g.strokeStyle = color;
        g.lineWidth = size * width;
        g.strokeText(str, 0, baseline + offset * size);
    }
    rim(.27, .098, pal[6]);
    rim(.264, .047, pal[6]);
    rim(.244, 0, pal[6]);
    rim(.20, .045, pal[5]);
    rim(.183, 0, '#fffdec');
    rim(.126, .04, pal[4]);
    rim(.109, .015, pal[4]);
    rim(.070, -.012, pal[0]);
    const fill = g.createLinearGradient(0, -.37 * size, 0, .38 * size);
    pal.slice(0, 4).forEach((color, i) => fill.addColorStop(i / 3, color));
    rim(.029, 0, fill);
    g.fillStyle = fill;
    g.fillText(str, 0, baseline);
    g.restore();
}

function star(x, y, fill) {
    g.save();
    g.translate(x, y);
    g.scale(16, 18);
    g.beginPath();
    g.moveTo(0, -1);
    g.quadraticCurveTo(.12, -.12, 1, 0);
    g.quadraticCurveTo(.12, .12, 0, 1);
    g.quadraticCurveTo(-.12, .12, -1, 0);
    g.quadraticCurveTo(-.12, -.12, 0, -1);
    g.closePath();
    g.lineJoin = 'round';
    g.strokeStyle = '#fffce1';
    g.lineWidth = .30;
    g.stroke();
    g.fillStyle = fill;
    g.fill();
    g.restore();
}

// Eight rows for the two languages. Keep a transparent gutter between rows for filtering.
const labels = ['ТОЧНО!', 'ОТЛИЧНО!', 'СУПЕР!', 'ВЕЛИКОЛЕПНО!', 'GREAT!', 'PERFECT!', 'AWESOME!', 'AMAZING!'];
const sizes = [54, 49, 54, 39, 54, 51, 47, 51];
labels.forEach((word, row) => candy(word, 192, 36 + row * 80, sizes[row], 0));
for (let i = 0; i < 3; i++) candy('×' + (i + 2), 48 + i * 96, 676, 54, i === 2 ? 2 : 1, -.12);
star(312, 680, '#ffce17');
star(360, 680, '#ffffff');

// A single translucent burst behind the lettering, animated separately in Unity.
g.save();
g.translate(192, 760);
g.scale(190, 38);
const halo = g.createRadialGradient(0, 0, 0, 0, 0, 1);
halo.addColorStop(0, '#fff5b4df');
halo.addColorStop(1, '#ffec8800');
g.fillStyle = halo;
g.fillRect(-1, -1, 2, 2);
for (let i = 0; i < 14; i++) {
    g.save();
    g.rotate(i * Math.PI / 7 + .04);
    g.fillStyle = i % 2 ? '#fffbd9cc' : '#ffe05bc9';
    g.beginPath();
    g.moveTo(0, -.06);
    g.lineTo(.94, 0);
    g.lineTo(0, .06);
    g.fill();
    g.restore();
}
g.restore();
for (let row = 0; row < 9; row++) {
    const cells = row < 8 ? [[0, 768]] : [[0,192],[192,192],[384,192],[576,96],[672,96]];
    for (const [x, w] of cells) {
        const { data } = g.getImageData(x, 160 * row, w, 160);
        let pixels = 0;
        for (let k = 3; k < data.length; k += 4) {
            if (!data[k]) continue;
            const col = (k >> 2) % w, line = Math.floor((k >> 2) / w);
            if (col < 3 || col >= w - 3 || line < 3 || line >= 157) throw Error('Tight gutter in row ' + row + ' at ' + col + ',' + line);
            pixels++;
        }
        if (pixels < 300) throw Error('Empty frame in row ' + row);
    }
}
fs.writeFileSync(path.join(dir, 'Combo.png'), atlas.toBuffer('image/png'));
