"use strict";

const header = document.querySelector(".header");
function updateHeader() {
  header.classList.toggle("scrolled", window.scrollY > 4);
}
window.addEventListener("scroll", updateHeader, { passive: true });
updateHeader();

const demo = document.getElementById("demo");
const trigger = document.getElementById("demo-trigger");
const field = document.getElementById("demo-field");
const pill = document.getElementById("demo-pill");
const pillLabel = document.getElementById("demo-pill-label");
const keyLabel = document.getElementById("key-label");
const status = document.getElementById("demo-status");
const transcript = "Please update the release notes, attach the Windows installer, and keep the setup steps short.";
let input = null;
let processing = 0;

function setState(state, message, hint) {
  demo.dataset.state = state;
  pill.hidden = state === "idle";
  pillLabel.textContent = message;
  keyLabel.textContent = hint;
  status.textContent = message;
}

function clearField() {
  const placeholder = document.createElement("span");
  placeholder.className = "placeholder";
  placeholder.textContent = "Your transcript appears here";
  field.replaceChildren(placeholder);
}

function begin(source) {
  if (input || processing) return false;
  input = source;
  clearField();
  setState("recording", "Recording", "Release to finish");
  return true;
}

function finish(source) {
  if (input !== source) return;
  input = null;
  setState("processing", "Transcribing…", "Processing");
  processing = window.setTimeout(() => {
    processing = 0;
    field.textContent = transcript;
    setState("pasted", "Paste sent", "Try again");
    status.textContent = "Sample transcript inserted. " + transcript;
  }, 630);
}

function reset() {
  window.clearTimeout(processing);
  input = null;
  processing = 0;
  clearField();
  setState("idle", "", "Hold to try");
}

trigger.addEventListener("pointerdown", (event) => {
  if (event.button === 0 && begin("pointer")) trigger.setPointerCapture(event.pointerId);
});
trigger.addEventListener("pointerup", () => finish("pointer"));
trigger.addEventListener("lostpointercapture", () => finish("pointer"));
trigger.addEventListener("pointercancel", reset);
trigger.addEventListener("click", (event) => {
  if (event.detail === 0 && begin("assistive")) finish("assistive");
});

function shortcut(event) {
  return event.code === "Space" && event.ctrlKey && event.altKey && !event.shiftKey && !event.metaKey;
}

document.addEventListener("keydown", (event) => {
  if (event.code === "Escape" && input) {
    reset();
    return;
  }
  if (shortcut(event) || (event.target === trigger && ["Enter", "Space"].includes(event.code))) {
    event.preventDefault();
    if (!event.repeat) begin(shortcut(event) ? "shortcut" : "button");
  }
});

document.addEventListener("keyup", (event) => {
  if (input === "shortcut" && ["Space", "ControlLeft", "ControlRight", "AltLeft", "AltRight"].includes(event.code)) {
    event.preventDefault();
    finish("shortcut");
  } else if (input === "button" && ["Enter", "Space"].includes(event.code)) {
    event.preventDefault();
    finish("button");
  }
});

window.addEventListener("blur", () => { if (input) reset(); });
document.getElementById("demo-reset").addEventListener("click", reset);

const swatches = document.querySelectorAll("[data-accent-choice]");
swatches.forEach((swatch) => swatch.addEventListener("click", () => {
  demo.dataset.accent = swatch.dataset.accentChoice;
  swatches.forEach((button) => button.setAttribute("aria-pressed", String(button === swatch)));
}));

const shot = document.getElementById("app-shot");
const screenshotTabs = document.querySelectorAll("[data-shot]");
const screenshots = {
  light: ["assets/overview-light.png", "GPT Voice Windows setup with ChatGPT sign-in, microphone access, and practice"],
  dark: ["assets/appearance-dark.png", "GPT Voice Windows appearance settings with theme options, seven accents, and a recording bar preview"]
};
function showScreenshot(theme) {
  shot.src = screenshots[theme][0];
  shot.alt = screenshots[theme][1];
  screenshotTabs.forEach((button) => button.setAttribute("aria-pressed", String(button.dataset.shot === theme)));
}
screenshotTabs.forEach((button) => button.addEventListener("click", () => showScreenshot(button.dataset.shot)));
if (window.matchMedia("(prefers-color-scheme: dark)").matches) showScreenshot("dark");
