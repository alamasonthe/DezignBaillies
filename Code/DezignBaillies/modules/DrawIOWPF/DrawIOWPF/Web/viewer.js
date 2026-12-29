'use strict';

const host = window.chrome.webview;
const container = document.getElementById('diagram');
const margin = 20;

// Visible part of the diagram, in the units of the diagram.
const view = { left: 0, top: 0, scale: 1 };

// Size of the window at the last update, and whether the user still sees the diagram as it was fitted.
const size = { width: 0, height: 0 };
let isFitted = false;
let graph;
let drawing;
let bounds;

// Rectangle of each table, by id, and the tables that react to a click.
let tables = new Map();
let clickable = new Set();
let hovered;

// Tables outlined while the user composes a list. Without list, it is undefined and no table can be dragged.
let selected;

// Columns that have a star at the end of their row, by id, and whether each one is a favorite.
let favorites = new Map();

// Width of the space where a star reacts, in the units of the diagram. Below this scale, the stars are too small to be used.
const starWidth = 24;
const minimalStarScale = 0.3;

// Below this distance, in pixels, the mouse has not moved: it is a click.
const clickTolerance = 4;

// draw.io draws a diagram once. Zoom and pan only move the view, which stays fast with many tables.
function draw(diagram) {
  const file = new DOMParser().parseFromString(diagram, 'text/xml');
  const model = file.querySelector('mxGraphModel');
  if (file.querySelector('parsererror') || !model)
    throw new Error('The diagram file is not valid.');

  graph?.destroy();
  container.replaceChildren();
  graph = new Graph(container);
  graph.setEnabled(false);
  graph.setTooltips(false);
  new mxCodec(file).decode(model, graph.getModel());

  drawing = container.querySelector('svg');
  bounds = graph.getGraphBounds();
  tables = new Map(graph.getChildVertices(graph.getDefaultParent()).map(cell => [cell.id, graph.view.getState(cell)]));
  outline();
  drawStars();
}

// The changed table stays at the same place of the window, with the same zoom. When it is new or removed, another table stays.
function show(diagram, changed) {
  const previous = tables;
  hover(undefined);
  draw(diagram);

  const anchor = previous.has(changed) && tables.has(changed) ? changed : findCentralTable(previous);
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
  for (const [id, table] of tables) {
    if (!previous.has(id))
      frame(table, 'added').addEventListener('animationend', event => event.target.remove());
  }
}

// Among the tables of both diagrams, returns the closest to the center of the window.
function findCentralTable(previous) {
  const x = view.left + container.clientWidth / view.scale / 2;
  const y = view.top + container.clientHeight / view.scale / 2;
  const distance = ({ x: left, y: top, width, height }) => Math.hypot(left + width / 2 - x, top + height / 2 - y);
  return [...previous.keys()].filter(id => tables.has(id))
    .sort((first, second) => distance(previous.get(first)) - distance(previous.get(second)))[0];
}

// Moves the view only as much as necessary to see a table.
function reveal(table) {
  const gap = margin / view.scale;
  const move = (start, size, position, length) =>
    Math.min(Math.max(start, position + length + gap - size / view.scale), position - gap);
  view.left = move(view.left, container.clientWidth, table.x, table.width);
  view.top = move(view.top, container.clientHeight, table.y, table.height);
}

// Draws a rectangle around a table. It belongs to the page, never to the diagram.
function frame({ x, y, width, height }, name) {
  const rectangle = document.createElementNS('http://www.w3.org/2000/svg', 'rect');
  for (const [property, value] of Object.entries({ x, y, width, height }))
    rectangle.setAttribute(property, value);
  rectangle.setAttribute('class', name);
  drawing.append(rectangle);
  return rectangle;
}

// The outline is outside the table, so it hides neither the text nor the frame of the table under the mouse.
function outline() {
  const gap = 4;
  drawing?.querySelectorAll('.selected').forEach(rectangle => rectangle.remove());
  for (const id of selected ?? []) {
    const table = tables.get(id);
    if (table)
      frame({ x: table.x - gap, y: table.y - gap, width: table.width + 2 * gap, height: table.height + 2 * gap }, 'selected');
  }
}

// Returns the place of a star, at the end of the row of its column, or nothing when the diagram does not contain the column.
function getStar(id) {
  const row = graph.view.getState(graph.getModel().getCell(id));
  return row && { x: row.x + row.width - starWidth, y: row.y, width: starWidth, height: row.height };
}

// As the outline, the stars belong to the page, never to the diagram.
function drawStars() {
  drawing?.querySelectorAll('.star').forEach(star => star.remove());
  if (!drawing)
    return;

  for (const [id, isFavorite] of favorites) {
    const place = getStar(id);
    if (!place)
      continue;

    const points = Array.from({ length: 10 }, (_, index) => {
      const [radius, angle] = [index % 2 ? 3 : 7, index * Math.PI / 5];
      return `${place.x + place.width / 2 + radius * Math.sin(angle)},${place.y + place.height / 2 - radius * Math.cos(angle)}`;
    });
    const star = document.createElementNS('http://www.w3.org/2000/svg', 'polygon');
    star.setAttribute('points', points.join(' '));
    star.setAttribute('class', isFavorite ? 'star favorite' : 'star');
    const title = document.createElementNS('http://www.w3.org/2000/svg', 'title');
    title.textContent = isFavorite ? 'Remove from the favorites' : 'Add to the favorites';
    star.append(title);
    drawing.append(star);
  }
}

function findStar(event) {
  return view.scale < minimalStarScale ? undefined : [...favorites.keys()].find(id => contains(getStar(id), event));
}

function contains(area, event) {
  const x = view.left + event.clientX / view.scale;
  const y = view.top + event.clientY / view.scale;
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
  const { clientWidth: width, clientHeight: height } = container;
  view.scale = Math.min(1, (width - 2 * margin) / bounds.width, (height - 2 * margin) / bounds.height);
  view.left = bounds.x + (bounds.width - width / view.scale) / 2;
  view.top = bounds.y + (bounds.height - height / view.scale) / 2;
  isFitted = true;
  update();
}

// A diagram that the user has not moved fits again. Otherwise, the center of the window stays in place.
function resize() {
  const { clientWidth: width, clientHeight: height } = container;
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
  drawing.classList.toggle('distant', view.scale < minimalStarScale);
  drawing.setAttribute('viewBox',
    [view.left, view.top, container.clientWidth / view.scale, container.clientHeight / view.scale].join(' '));
}

// The given point of the window stays in place.
function zoom(factor, x = container.clientWidth / 2, y = container.clientHeight / 2) {
  const scale = Math.min(Math.max(view.scale * factor, 0.002), 8);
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
    pressed = event.button === 0 ? { x: event.clientX, y: event.clientY, id: findTable(event), star: findStar(event) } : undefined;
  });
  container.addEventListener('pointerup', event => {
    if (pressed?.star !== undefined) {
      if (pressed.star === findStar(event))
        host.postMessage(`favorite ${pressed.star}`);
    } else if (clickable.has(pressed?.id) && pressed.id === findTable(event))
      host.postMessage(`clicked ${pressed.id}`);
    pressed = undefined;
  });
  container.addEventListener('pointerleave', () => hover(undefined));
  container.addEventListener('pointermove', event => {
    if (!container.hasPointerCapture(event.pointerId)) {
      // The star reacts instead of its table.
      const isOnStar = findStar(event) !== undefined;
      container.classList.toggle('on-star', isOnStar);
      hover(isOnStar ? undefined : findTable(event));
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

// The colors of the drawing have a light and a dark value, so nothing is drawn again.
function setTheme(theme) {
  const style = document.documentElement.style;
  style.colorScheme = theme.scheme;
  style.setProperty('--background', theme.background);
  style.setProperty('--text', theme.text);
  style.setProperty('--border', theme.border);
  style.setProperty('--accent', theme.accent);
}

// The theme is an object. The diagram is a text, never used as code or HTML.
host.addEventListener('message', event => {
  if (typeof event.data !== 'string') {
    setTheme(event.data);
    return;
  }

  const [kind, ...lines] = event.data.split('\n');
  if (kind === 'selection') {
    selected = lines[0]?.split('\t');
    outline();
    return;
  }

  if (kind === 'favorites') {
    favorites = new Map(lines.map(line => line.split('\t')).map(([id, value]) => [id, value === '1']));
    drawStars();
    return;
  }

  try {
    const isFirst = !drawing;
    const [anchor, ids, ...diagram] = lines;
    clickable = new Set(ids.split('\t'));
    show(diagram.join('\n'), anchor);
    if (isFirst) {
      start();
      document.getElementById('progress').remove();
    }
  } catch (error) {
    host.postMessage(`failed ${error.message}`);
  }
});
host.postMessage('ready');
