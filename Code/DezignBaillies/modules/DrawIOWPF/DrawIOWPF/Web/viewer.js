'use strict';

const host = window.chrome.webview;
const container = document.getElementById('diagram');
const margin = 20;

// Visible part of the diagram, in the units of the diagram.
const view = { left: 0, top: 0, scale: 1 };
let graph;
let drawing;
let bounds;

// Rectangle of each table, by id, and the tables that react to a click.
let tables = new Map();
let clickable = new Set();
let hovered;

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
}

// The anchor is a table that stays at the same place of the window, with the same zoom.
function show(diagram, anchor) {
  const previous = tables;
  hover(undefined);
  draw(diagram);

  const [before, after] = [previous.get(anchor), tables.get(anchor)];
  if (!before || !after) {
    fit();
    return;
  }

  view.left += after.x - before.x;
  view.top += after.y - before.y;
  update();
  for (const [id, table] of tables) {
    if (!previous.has(id))
      frame(table, 'added').addEventListener('animationend', event => event.target.remove());
  }
}

// Draws a rectangle around a table. It belongs to the page, never to the diagram.
function frame(table, name) {
  const rectangle = document.createElementNS('http://www.w3.org/2000/svg', 'rect');
  for (const property of ['x', 'y', 'width', 'height'])
    rectangle.setAttribute(property, table[property]);
  rectangle.setAttribute('class', name);
  drawing.append(rectangle);
  return rectangle;
}

function findClickableTable(event) {
  const x = view.left + event.clientX / view.scale;
  const y = view.top + event.clientY / view.scale;
  return [...clickable].find(id => {
    const table = tables.get(id);
    return table && x >= table.x && x <= table.x + table.width && y >= table.y && y <= table.y + table.height;
  });
}

// The pointer and a frame show that a table reacts to a click.
function hover(id) {
  if (id === hovered)
    return;

  hovered = id;
  drawing?.querySelector('.hovered')?.remove();
  container.classList.toggle('clickable', id !== undefined);
  if (id !== undefined)
    frame(tables.get(id), 'hovered');
}

function fit() {
  const { clientWidth: width, clientHeight: height } = container;
  view.scale = Math.min(1, (width - 2 * margin) / bounds.width, (height - 2 * margin) / bounds.height);
  view.left = bounds.x + (bounds.width - width / view.scale) / 2;
  view.top = bounds.y + (bounds.height - height / view.scale) / 2;
  update();
}

function update() {
  drawing.setAttribute('viewBox',
    [view.left, view.top, container.clientWidth / view.scale, container.clientHeight / view.scale].join(' '));
}

// The given point of the window stays in place.
function zoom(factor, x = container.clientWidth / 2, y = container.clientHeight / 2) {
  const scale = Math.min(Math.max(view.scale * factor, 0.002), 8);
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
    pressed = event.button === 0 ? { x: event.clientX, y: event.clientY, id: findClickableTable(event) } : undefined;
  });
  container.addEventListener('pointerup', event => {
    if (pressed?.id !== undefined && pressed.id === findClickableTable(event))
      host.postMessage(`clicked ${pressed.id}`);
    pressed = undefined;
  });
  container.addEventListener('pointerleave', () => hover(undefined));
  container.addEventListener('pointermove', event => {
    if (!container.hasPointerCapture(event.pointerId)) {
      hover(findClickableTable(event));
      return;
    }

    if (pressed) {
      if (Math.hypot(event.clientX - pressed.x, event.clientY - pressed.y) <= clickTolerance)
        return;

      // The diagram catches up with the mouse, then follows it.
      view.left -= (event.clientX - pressed.x - event.movementX) / view.scale;
      view.top -= (event.clientY - pressed.y - event.movementY) / view.scale;
      pressed = undefined;
      hover(undefined);
    }

    view.left -= event.movementX / view.scale;
    view.top -= event.movementY / view.scale;
    update();
  });
  window.addEventListener('resize', update);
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
}

// The theme is an object. The diagram is a text, never used as code or HTML.
host.addEventListener('message', event => {
  if (typeof event.data !== 'string') {
    setTheme(event.data);
    return;
  }

  try {
    const isFirst = !drawing;
    const [anchor, ids, ...diagram] = event.data.split('\n');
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
