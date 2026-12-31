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

// Kinds of marks, from the end of the rows. For each one, whether each column is marked, by id.
let marks = new Map();

// Outline of each kind of mark, around its center, and what a click does.
const markKinds = {
  Favorite: {
    points: Array.from({ length: 10 }, (_, index) => {
      const [radius, angle] = [index % 2 ? 3 : 7, index * Math.PI / 5];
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
const markWidth = 24;
const minimalMarkScale = 0.3;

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
  drawMarks();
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

// Returns the place of a mark, at the end of the row of its column, or nothing when the diagram does not contain the column.
function getMark(kind, id) {
  const row = graph.view.getState(graph.getModel().getCell(id));
  const end = row && row.x + row.width - [...marks.keys()].indexOf(kind) * markWidth;
  return row && { x: end - markWidth, y: row.y, width: markWidth, height: row.height };
}

// As the outline, the marks belong to the page, never to the diagram.
function drawMarks() {
  drawing?.querySelectorAll('.mark').forEach(mark => mark.remove());
  if (!drawing)
    return;

  for (const [kind, columns] of marks) {
    const { points, add, remove } = markKinds[kind];
    for (const [id, isMarked] of columns) {
      const place = getMark(kind, id);
      if (!place)
        continue;

      const [x, y] = [place.x + place.width / 2, place.y + place.height / 2];
      const mark = document.createElementNS('http://www.w3.org/2000/svg', 'polygon');
      mark.setAttribute('points', points.map(([left, top]) => `${x + left},${y + top}`).join(' '));
      mark.setAttribute('class', isMarked ? 'mark marked' : 'mark');
      mark.dataset.kind = kind;
      const title = document.createElementNS('http://www.w3.org/2000/svg', 'title');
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

  for (const [kind, columns] of marks) {
    const id = [...columns.keys()].find(id => contains(getMark(kind, id), event));
    if (id !== undefined)
      return `${kind} ${id}`;
  }

  return undefined;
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
  document.getElementById('percentage').textContent = view.scale < 0.01 ? '< 1%' : `${Math.round(view.scale * 100)}%`;
  drawing.classList.toggle('distant', view.scale < minimalMarkScale);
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
      const isOnMark = findMark(event) !== undefined;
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

// The colors of the drawing have a light and a dark value, so nothing is drawn again.
function setTheme(theme) {
  const style = document.documentElement.style;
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

  if (kind === 'marks') {
    marks = new Map();
    for (const [mark, id, value] of lines.map(line => line.split('\t'))) {
      if (!marks.has(mark))
        marks.set(mark, new Map());
      marks.get(mark).set(id, value === '1');
    }

    drawMarks();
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
