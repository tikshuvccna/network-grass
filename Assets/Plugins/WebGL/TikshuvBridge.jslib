// Unity -> page. The page (Assets/WebGLTemplates/TikshuvGrass/tg/app.js) defines window.TG.onUnityEvent.
mergeInto(LibraryManager.library, {
  TG_Event: function (name, arg) {
    var n = UTF8ToString(name), a = UTF8ToString(arg);
    try { if (window.TG && window.TG.onUnityEvent) window.TG.onUnityEvent(n, a); } catch (e) { console.error(e); }
  }
});
