'use strict';

let host = window.chrome.webview;
let container = document.getElementById('diagram');
let margin = 20;

// Visible part of the diagram, in the units of the diagram.
let view = { left: 0, top: 0, scale: 1 };

// Size of the window at the last update, and whether the user still sees the diagram as it was fitted.
let size = { width: 0, height: 0 };
let isFitted = false;
let rows = new Map();
let revision = 0;
let drawing;
let bounds;

// Rectangle of each table, by id, and the tables that react to a click.
let tables = new Map();
let clickable = new Set();
let hovered;

// Tables outlined while the user composes a list. Without list, it is undefined and no table can be dragged.
let selected;

// The same left-to-right order is used for drawing, keyboard navigation and hit testing.
let markOrder = ['PerspectiveFavorite', 'Favorite'];
let marks = new Map();

// Outline of each kind of mark, around its center, and what a click does.
let markKinds = {
  Favorite: {
    points: Array.from({ length: 10 }, (_, index) => {
      let [radius, angle] = [index % 2 ? 3 : 7, index * Math.PI / 5];
      return [radius * Math.sin(angle), -radius * Math.cos(angle)];
    }),
    add: 'Add to the favorites',
    remove: 'Remove from the favorites'
  },
  PerspectiveFavorite: {
    points: [[-4.5, -7], [4.5, -7], [4.5, 7], [0, 3], [-4.5, 7]],
    add: 'Add to the favorites of the perspective',
    remove: 'Remove from the favorites of the perspective'
  }
};

// Width of the space where a mark reacts, in the units of the diagram. Below this scale, the marks are too small to be used.
let markWidth = 20;
let minimalMarkScale = 0.3;

// Below this distance, in pixels, the mouse has not moved: it is a click.
let clickTolerance = 4;

// The ER renderer outputs one group per table. Align its row rectangles with
// the generator's comments, which keep the column IDs through filtering.
function diagramBox(element) {
  let box = element.getBBox();
  let transform = drawing.getCTM().inverse().multiply(element.getCTM());
  let point = new DOMPoint(box.x, box.y).matrixTransform(transform);
  return { x: point.x, y: point.y, width: box.width * transform.a, height: box.height * transform.d };
}

function indexTables(diagram) {
  tables = new Map();
  rows = new Map();
  let attributes = new Map();
  for (let group of drawing.querySelectorAll('g.node[data-id]')) {
    let id = group.dataset.id;
    group.dataset.tableId = id;
    tables.set(id, diagramBox(group.querySelector('.outer-path') ?? group));
    attributes.set(id, group.querySelectorAll('.row-rect-odd > rect, .row-rect-even > rect'));
  }
  for (let match of diagram.matchAll(/^[ \t]*%% column (\S+) (\d+) (\S+)[ \t]*$/gm)) {
    let [, table, index, id] = match;
    let row = attributes.get(table)?.[Number(index) - 1];
    if (row)
      rows.set(id, diagramBox(row));
  }
}

// The viewer accepts ER diagrams only. Do not execute configuration directives,
// bind links or insert the source text into the document.
async function render(diagram) {
  if (!/^\s*erDiagram\b/.test(diagram) || /%%\s*\{/.test(diagram))
    throw new Error('Expected a Mermaid entity relationship diagram without configuration directives.');

  let result = await mermaid.render('mermaidDiagram', diagram);
  let file = new DOMParser().parseFromString(result.svg, 'image/svg+xml');
  let svg = file.documentElement;
  if (svg.localName !== 'svg' || file.querySelector('parsererror'))
    throw new Error('The rendered diagram is not valid.');

  svg.querySelectorAll('script, style, a, foreignObject, image, animate, animateMotion, animateTransform, set').forEach(node => node.remove());
  // Keep the font metrics and stroke widths Mermaid used to lay out the SVG.
  svg.style.removeProperty('max-width');
  return svg;
}

// Keep Mermaid's table bounds and relationship anchors.
function prepareColumns(group, hideTypes, labels) {
  let attributes = [...group.querySelectorAll('.row-rect-odd, .row-rect-even')];
  if (!attributes.length)
    return;

  for (let row of attributes) {
    let original = labels?.[row.dataset.id];
    if (Array.isArray(original)) {
      row.querySelector('.attribute-name').textContent = original[0];
      if (!hideTypes)
        row.querySelector('.attribute-type').textContent = original[1];
    }
    if (hideTypes)
      row.querySelector('.attribute-type')?.remove();
    row.querySelector('.attribute-comment')?.remove();
  }
  layoutColumns(group);
}

function layoutColumns(group) {
  let row = group.querySelector('.row-rect-odd > rect, .row-rect-even > rect');
  if (!row)
    return;
  let columns = ['attribute-keys', 'attribute-name'];
  if (group.querySelector('.attribute-type'))
    columns.push('attribute-type');
  let cells = columns.map(name => [...group.querySelectorAll('.' + name)]);
  for (let item of cells.flat())
    item.removeAttribute('textLength');
  let widths = cells.map(items => items.reduce((width, item) => Math.max(width, item.getComputedTextLength()), 0));
  let { x, width } = row.getBBox();
  let available = width - marks.size * markWidth;
  let total = widths.reduce((sum, value) => sum + value, 0);
  let padding = Math.min(20, Math.max(4, (available - total) / columns.length));
  let textSpace = Math.max(1, available - padding * columns.length);
  if (total > textSpace)
    widths = widths.map(value => value * textSpace / total);
  // Extra space belongs to the name. A table without a key still has an empty key column.
  widths[1] += Math.max(0, textSpace - total);
  for (let [index, items] of cells.entries()) {
    let size = widths[index] + padding;
    for (let item of items) {
      if (total > textSpace && item.getComputedTextLength() > widths[index]) {
        item.setAttribute('lengthAdjust', 'spacingAndGlyphs');
        item.setAttribute('textLength', widths[index]);
      }
      item.setAttribute('x', index === 0 ? x + size / 2 : x + padding / 2);
      item.setAttribute('text-anchor', index === 0 ? 'middle' : 'start');
    }
    x += size;
  }
}

function draw(svg, diagram) {
  container.replaceChildren(svg);
  drawing = svg;
  svg.querySelectorAll('.node .divider').forEach(path => path.remove());
  if (/^[ \t]*%% column /m.test(diagram)) {
    let hideTypes = /^[ \t]*%% hide-types[ \t]*$/m.test(diagram);
    let labels = new Map();
    for (let [, table, json] of diagram.matchAll(/^[ \t]*%% labels (\S+) (.+)$/gm))
      labels.set(table, JSON.parse(json));
    for (let group of svg.querySelectorAll('g.node[data-id]'))
      prepareColumns(group, hideTypes, labels.get(group.dataset.id));
  }
  let { x, y, width, height } = svg.viewBox.baseVal;
  bounds = { x, y, width: width || 1, height: height || 1 };
  indexTables(diagram);
  outline();
  drawMarks();
}

// The changed table stays at the same place of the window, with the same zoom. When it is new or removed, another table stays.
function show(svg, diagram, changed) {
  let previous = tables;
  hover(undefined);
  draw(svg, diagram);

  let anchor = previous.has(changed) && tables.has(changed) ? changed : findCentralTable(previous);
  if (anchor === undefined) {
    fit();
    return;
  }

  isFitted = false;
  view.left += tables.get(anchor).x - previous.get(anchor).x;
  view.top += tables.get(anchor).y - previous.get(anchor).y;
  if (tables.has(changed) && !previous.has(changed))
    reveal(tables.get(changed));
  update();
  for (let [id, table] of tables) {
    if (!previous.has(id))
      frame(table, 'added').addEventListener('animationend', event => event.target.remove());
  }
}

// Among the tables of both diagrams, returns the closest to the center of the window.
function findCentralTable(previous) {
  let x = view.left + container.clientWidth / view.scale / 2;
  let y = view.top + container.clientHeight / view.scale / 2;
  let distance = ({ x: left, y: top, width, height }) => Math.hypot(left + width / 2 - x, top + height / 2 - y);
  return [...previous.keys()].filter(id => tables.has(id))
    .sort((first, second) => distance(previous.get(first)) - distance(previous.get(second)))[0];
}

// Moves the view only as much as necessary to see a table.
function reveal(table) {
  let gap = margin / view.scale;
  let move = (start, size, position, length) =>
    Math.min(Math.max(start, position + length + gap - size / view.scale), position - gap);
  view.left = move(view.left, container.clientWidth, table.x, table.width);
  view.top = move(view.top, container.clientHeight, table.y, table.height);
}

// Draws a rectangle around a table. It belongs to the page, never to the diagram.
function frame({ x, y, width, height }, name) {
  let rectangle = document.createElementNS('http://www.w3.org/2000/svg', 'rect');
  for (let [property, value] of Object.entries({ x, y, width, height }))
    rectangle.setAttribute(property, value);
  rectangle.setAttribute('class', name);
  drawing.append(rectangle);
  return rectangle;
}

// The outline is outside the table, so it hides neither the text nor the frame of the table under the mouse.
function outline() {
  let gap = 4;
  drawing?.querySelectorAll('.selected').forEach(rectangle => rectangle.remove());
  for (let id of selected ?? []) {
    let table = tables.get(id);
    if (table)
      frame({ x: table.x - gap, y: table.y - gap, width: table.width + 2 * gap, height: table.height + 2 * gap }, 'selected');
  }
}

// Returns the place of a mark, at the end of the row of its column, or nothing when the diagram does not contain the column.
function getMark(kind, id) {
  let row = rows.get(id);
  if (!row)
    return undefined;
  let x = row.x + row.width - (marks.size - [...marks.keys()].indexOf(kind)) * markWidth;
  return { x, y: row.y, width: markWidth, height: row.height };
}

// As the outline, the marks belong to the page, never to the diagram.
function drawMarks() {
  drawing?.querySelectorAll('.mark').forEach(mark => mark.remove());
  if (!drawing)
    return;

  for (let [kind, columns] of marks) {
    let { points, add, remove } = markKinds[kind];
    for (let [id, isMarked] of columns) {
      let place = getMark(kind, id);
      if (!place)
        continue;

      let [x, y] = [place.x + place.width / 2, place.y + place.height / 2];
      let mark = document.createElementNS('http://www.w3.org/2000/svg', 'polygon');
      mark.setAttribute('points', points.map(([left, top]) => `${x + left},${y + top}`).join(' '));
      mark.setAttribute('class', isMarked ? 'mark marked' : 'mark');
      mark.dataset.kind = kind;
      mark.dataset.columnId = id;
      mark.setAttribute('role', 'button');
      mark.setAttribute('aria-label', isMarked ? remove : add);
      mark.setAttribute('aria-pressed', String(isMarked));
      mark.setAttribute('tabindex', '0');
      mark.addEventListener('keydown', event => {
        if (event.key === 'Enter' || event.key === ' ') {
          event.preventDefault();
          host.postMessage(`marked ${kind} ${id}`);
        }
      });
      let title = document.createElementNS('http://www.w3.org/2000/svg', 'title');
      title.textContent = isMarked ? remove : add;
      mark.append(title);
      drawing.append(mark);
    }
  }
}

// Returns the kind of the mark under the mouse and the id of its column, as the application receives them.
function findMark(event) {
  if (view.scale < minimalMarkScale)
    return undefined;

  for (let [kind, columns] of marks) {
    let id = [...columns.keys()].find(id => contains(getMark(kind, id), event));
    if (id !== undefined)
      return `${kind} ${id}`;
  }

  return undefined;
}

function contains(area, event) {
  let x = view.left + event.clientX / view.scale;
  let y = view.top + event.clientY / view.scale;
  return area && x >= area.x && x <= area.x + area.width && y >= area.y && y <= area.y + area.height;
}

function findTable(event) {
  return [...tables.keys()].find(id => contains(tables.get(id), event));
}

// The pointer and a frame show that a table reacts to a click.
function hover(id) {
  if (id === hovered)
    return;

  hovered = id;
  drawing?.querySelector('.hovered')?.remove();
  container.classList.toggle('clickable', clickable.has(id));
  container.classList.toggle('draggable', id !== undefined && selected !== undefined && !clickable.has(id));
  if (clickable.has(id))
    frame(tables.get(id), 'hovered');
}

function fit() {
  let { clientWidth: width, clientHeight: height } = container;
  isFitted = true;
  if (width <= 2 * margin || height <= 2 * margin)
    return;
  let extent = bounds.width;
  view.scale = Math.min(1, (width - 2 * margin) / extent, (height - 2 * margin) / bounds.height);
  view.left = bounds.x + (extent - width / view.scale) / 2;
  view.top = bounds.y + (bounds.height - height / view.scale) / 2;
  update();
}

// A diagram that the user has not moved fits again. Otherwise, the center of the window stays in place.
function resize() {
  let { clientWidth: width, clientHeight: height } = container;
  if (!width || !height)
    return;

  if (isFitted) {
    fit();
    return;
  }

  view.left += (size.width - width) / 2 / view.scale;
  view.top += (size.height - height) / 2 / view.scale;
  update();
}

function update() {
  size.width = container.clientWidth;
  size.height = container.clientHeight;
  document.getElementById('percentage').textContent = view.scale < 0.01 ? '< 1%' : `${Math.round(view.scale * 100)}%`;
  drawing.classList.toggle('distant', view.scale < minimalMarkScale);
  drawing.setAttribute('viewBox',
    [view.left, view.top, container.clientWidth / view.scale, container.clientHeight / view.scale].join(' '));
}

// The given point of the window stays in place.
function zoom(factor, x = container.clientWidth / 2, y = container.clientHeight / 2) {
  let scale = Math.min(Math.max(view.scale * factor, 0.002), 8);
  isFitted = false;
  view.left += x / view.scale - x / scale;
  view.top += y / view.scale - y / scale;
  view.scale = scale;
  update();
}

function start() {
  container.addEventListener('wheel', event => zoom(event.deltaY < 0 ? 1.2 : 1 / 1.2, event.clientX, event.clientY));
  let pressed;
  container.addEventListener('pointerdown', event => {
    container.setPointerCapture(event.pointerId);
    pressed = event.button === 0 ? { x: event.clientX, y: event.clientY, id: findTable(event), mark: findMark(event) } : undefined;
  });
  container.addEventListener('pointerup', event => {
    if (pressed?.mark !== undefined) {
      if (pressed.mark === findMark(event))
        host.postMessage(`marked ${pressed.mark}`);
    } else if (clickable.has(pressed?.id) && pressed.id === findTable(event))
      host.postMessage(`clicked ${pressed.id}`);
    pressed = undefined;
  });
  container.addEventListener('pointerleave', () => hover(undefined));
  container.addEventListener('pointermove', event => {
    if (!container.hasPointerCapture(event.pointerId)) {
      // The mark reacts instead of its table.
      let isOnMark = findMark(event) !== undefined;
      container.classList.toggle('on-mark', isOnMark);
      hover(isOnMark ? undefined : findTable(event));
      return;
    }

    if (pressed) {
      if (Math.hypot(event.clientX - pressed.x, event.clientY - pressed.y) <= clickTolerance)
        return;

      // The application continues the drag of a table, so the page stops following the mouse.
      if (selected && pressed.id !== undefined) {
        container.releasePointerCapture(event.pointerId);
        host.postMessage(`dragged ${pressed.id}`);
        pressed = undefined;
        hover(undefined);
        return;
      }

      // The diagram catches up with the mouse, then follows it.
      view.left -= (event.clientX - pressed.x - event.movementX) / view.scale;
      view.top -= (event.clientY - pressed.y - event.movementY) / view.scale;
      pressed = undefined;
      hover(undefined);
    }

    isFitted = false;
    view.left -= event.movementX / view.scale;
    view.top -= event.movementY / view.scale;
    update();
  });
  window.addEventListener('resize', resize);
  document.getElementById('zoomIn').addEventListener('click', () => zoom(1.2));
  document.getElementById('zoomOut').addEventListener('click', () => zoom(1 / 1.2));
  document.getElementById('fit').addEventListener('click', fit);
}

// Theme changes leave the drawing and the viewport in place.
function setTheme(theme) {
  let style = document.documentElement.style;
  style.colorScheme = theme.scheme;
  style.setProperty('--background', theme.background);
  style.setProperty('--text', theme.text);
  style.setProperty('--border', theme.border);
  style.setProperty('--accent', theme.accent);
  style.setProperty('--surface', theme.surface);
  style.setProperty('--controlBorder', theme.controlBorder);
  style.setProperty('--hover', theme.hover);
}

// The theme is an object. The diagram is a text, never used as code or HTML.
host.addEventListener('message', async event => {
  if (typeof event.data !== 'string') {
    setTheme(event.data);
    return;
  }

  let [kind, ...lines] = event.data.split('\n');
  if (kind === 'selection') {
    selected = lines[0]?.split('\t');
    outline();
    return;
  }

  if (kind === 'marks') {
    let previousCount = marks.size;
    let incoming = new Map();
    for (let [mark, id, value] of lines.map(line => line.split('\t'))) {
      if (!Object.hasOwn(markKinds, mark))
        continue;
      if (!incoming.has(mark))
        incoming.set(mark, new Map());
      incoming.get(mark).set(id, value === '1');
    }

    marks = new Map(markOrder.filter(kind => incoming.has(kind)).map(kind => [kind, incoming.get(kind)]));
    if (drawing && previousCount !== marks.size)
      drawing.querySelectorAll('g.node[data-table-id]').forEach(layoutColumns);
    drawMarks();
    return;
  }

  if (kind !== 'diagram')
    return;

  // A slow render must never replace a more recent request.
  let current = ++revision;
  try {
    let [anchor, ids, ...source] = lines;
    let diagram = source.join('\n');
    let svg = await render(diagram);
    if (current !== revision)
      return;
    let isFirst = !drawing;
    clickable = new Set(ids.split('\t'));
    show(svg, diagram, anchor);
    if (isFirst) {
      start();
      document.getElementById('progress').remove();
    }
  } catch {
    if (current === revision)
      host.postMessage('failed The Mermaid entity relationship diagram could not be rendered.');
  }
});

try {
  mermaid.initialize({ startOnLoad: false, securityLevel: 'strict', suppressErrorRendering: true });
  host.postMessage('ready');
} catch {
  host.postMessage('failed The local Mermaid renderer could not be loaded.');
}
