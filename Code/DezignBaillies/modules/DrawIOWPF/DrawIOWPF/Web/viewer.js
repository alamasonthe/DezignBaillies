'use strict';

const host = window.chrome.webview;
const container = document.getElementById('diagram');
const margin = 20;

// Visible part of the diagram, in the units of the diagram.
const view = { left: 0, top: 0, scale: 1 };
let drawing;
let bounds;

// draw.io draws the diagram once. Zoom and pan only move the view, which stays fast with many tables.
function show(diagram) {
  const file = new DOMParser().parseFromString(diagram, 'text/xml');
  const model = file.querySelector('mxGraphModel');
  if (file.querySelector('parsererror') || !model)
    throw new Error('The diagram file is not valid.');

  const graph = new Graph(container);
  graph.setEnabled(false);
  graph.setTooltips(false);
  new mxCodec(file).decode(model, graph.getModel());

  drawing = container.querySelector('svg');
  bounds = graph.getGraphBounds();
  fit();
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
  container.addEventListener('pointerdown', event => container.setPointerCapture(event.pointerId));
  container.addEventListener('pointermove', event => {
    if (!container.hasPointerCapture(event.pointerId))
      return;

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
    show(event.data);
    start();
    document.getElementById('progress').remove();
    host.postMessage('shown');
  } catch (error) {
    host.postMessage(error.message);
  }
});
host.postMessage('ready');
