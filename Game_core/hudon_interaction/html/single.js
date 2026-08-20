// single.js 单例控制（游戏性页面专用）
// 用途：同一时刻只允许一个"游戏控制页面"存活（index/custom/game/presets/campaign/load 互斥），
//       防止多开导致状态冲突（时间控制/启动请求/预设选择会被互相覆盖）。
// 机制：BroadcastChannel 跨标签页通信 + 心跳自愈：
//   - 后打开的页面探测到已有存活页面 → 全屏遮挡提示 + 尝试自动关闭
//   - 主页面被关闭后，其他页面 3 秒内自动接管（自愈，不会永久卡死）
// 死循环防护（重要）：
//   - 浏览器只允许"脚本打开的窗口"自关；用户手动开的新标签页 window.close() 会被拦截。
//   - 因此新页面不依赖自关成功：遮挡层提供「使用本页」按钮 → 通知原主页面降级并自关，
//     本页接管成为主页面。无论浏览器是否允许自关，都不会卡死。
// 说明：HTML 工具页面（如 tool/tech_tree_editor.html）不引入本脚本，可独立多开不受限。
(function () {
  var CH = 'tl-game-single-v1';
  var MASTER_TIMEOUT = 3000;   // 主窗口心跳超时 → 本页接管
  var PROBE_WAIT = 350;        // 启动探测等待时长（ms）

  var ch = null;
  var isMaster = false;
  var lastBeat = 0;
  var beatTimer = null;
  var lostTimer = null;
  var overlay = null;

  function makeOverlay(mode) {
    // mode: 'dup' = 重复页面（提供接管按钮）；'taken' = 已被新页面接管（等待自关）
    if (document.getElementById('tlSingleOverlay')) return;
    overlay = document.createElement('div');
    overlay.id = 'tlSingleOverlay';
    overlay.style.cssText = 'position:fixed;inset:0;background:#070b14;color:#fff;z-index:999999;' +
      'display:flex;align-items:center;justify-content:center;font-family:"Microsoft YaHei",sans-serif;';
    var box = document.createElement('div');
    box.style.cssText = 'text-align:center;font-size:18px;letter-spacing:2px;line-height:2.4;max-width:560px;';

    if (mode === 'taken') {
      box.innerHTML = '本页已被新页面接管<br>' +
        '<span style="font-size:13px;color:rgba(255,255,255,0.5)">请使用新打开的页面，本页即将自动关闭</span>';
    } else {
      box.innerHTML = '已有游戏控制页面打开<br>' +
        '<span style="font-size:13px;color:rgba(255,255,255,0.5)" id="tlOverlayHint">请使用原页面，本页将在 2 秒后自动关闭</span>';
      // 按钮行：使用本页（接管）/ 留在原页（关闭本页）
      var btnRow = document.createElement('div');
      btnRow.style.cssText = 'margin-top:26px;display:flex;gap:14px;justify-content:center;';
      var btnUse = document.createElement('button');
      btnUse.textContent = '使用本页';
      btnUse.style.cssText = 'background:transparent;border:1px solid rgba(255,255,255,0.4);color:#fff;' +
        'padding:10px 26px;font-size:14px;font-family:inherit;cursor:pointer;letter-spacing:1px;transition:background 0.2s;';
      btnUse.onmouseover = function () { btnUse.style.background = 'rgba(255,255,255,0.15)'; };
      btnUse.onmouseout = function () { btnUse.style.background = 'transparent'; };
      btnUse.onclick = function () { takeOver(); };
      var btnStay = document.createElement('button');
      btnStay.textContent = '关闭本页';
      btnStay.style.cssText = 'background:transparent;border:1px solid rgba(255,255,255,0.15);color:rgba(255,255,255,0.6);' +
        'padding:10px 26px;font-size:14px;font-family:inherit;cursor:pointer;letter-spacing:1px;transition:background 0.2s;';
      btnStay.onmouseover = function () { btnStay.style.background = 'rgba(255,255,255,0.08)'; };
      btnStay.onmouseout = function () { btnStay.style.background = 'transparent'; };
      btnStay.onclick = function () { closeSelf(); };
      btnRow.appendChild(btnUse);
      btnRow.appendChild(btnStay);
      box.appendChild(btnRow);
    }
    overlay.appendChild(box);
    document.body.appendChild(overlay);

    if (mode !== 'taken') {
      // 先尝试自动关闭；若被浏览器拦截（2 秒后仍在），提示用户可接管
      setTimeout(function () {
        try { window.close(); } catch (e) {}
        setTimeout(function () {
          var hint = document.getElementById('tlOverlayHint');
          if (hint && document.getElementById('tlSingleOverlay')) {
            hint.textContent = '浏览器禁止自动关闭本页 —— 请点击「使用本页」接管，或手动关闭本标签页';
          }
        }, 2000);
      }, 2000);
    } else {
      // 被接管页面：尝试自关；失败则提示手动关闭
      setTimeout(function () {
        try { window.close(); } catch (e) {}
        setTimeout(function () {
          if (document.getElementById('tlSingleOverlay')) {
            box.innerHTML = '本页已被新页面接管<br>' +
              '<span style="font-size:13px;color:rgba(255,255,255,0.5)">浏览器禁止自动关闭本页 —— 请手动关闭本标签页</span>';
          }
        }, 2000);
      }, 800);
    }
  }

  function removeOverlay() {
    if (overlay && overlay.parentNode) overlay.parentNode.removeChild(overlay);
    overlay = null;
  }

  // 点击「使用本页」：通知原 master 降级，本页接管
  function takeOver() {
    try { ch.postMessage({ type: 'takeover' }); } catch (e) {}
    becomeMaster();
  }

  // 点击「关闭本页」：再次尝试自关（浏览器可能放行或仍拦截）
  function closeSelf() {
    try { window.close(); } catch (e) {}
    setTimeout(function () {
      var hint = document.getElementById('tlOverlayHint');
      if (hint && document.getElementById('tlSingleOverlay')) {
        hint.textContent = '浏览器禁止自动关闭本页 —— 请手动关闭本标签页，或点击「使用本页」接管';
      }
    }, 1500);
  }

  function becomeMaster() {
    if (isMaster) return;
    isMaster = true;
    removeOverlay();
    if (lostTimer) { clearInterval(lostTimer); lostTimer = null; }
    beatTimer = setInterval(function () {
      try { ch.postMessage({ type: 'beat' }); } catch (e) {}
    }, 1000);
    try { ch.postMessage({ type: 'master' }); } catch (e) {}
  }

  function onMessage(e) {
    var d = e.data;
    if (!d || typeof d !== 'object') return;
    if (d.type === 'probe' && isMaster) {
      // 新页面探测：回应自己存活
      try { ch.postMessage({ type: 'master' }); } catch (e) {}
      return;
    }
    if (d.type === 'takeover') {
      // 新页面要求接管：本页降级（停止心跳、显示被接管提示并尝试自关）
      if (isMaster) {
        isMaster = false;
        if (beatTimer) { clearInterval(beatTimer); beatTimer = null; }
        makeOverlay('taken');
      }
      return;
    }
    if (d.type === 'beat' || d.type === 'master') {
      lastBeat = Date.now();
      if (!isMaster && !overlay) {
        makeOverlay('dup');   // 主页面还在 → 本页遮挡并尝试关闭（可接管）
      }
    }
  }

  function init() {
    try {
      ch = new BroadcastChannel(CH);
      ch.onmessage = onMessage;
      lastBeat = Date.now();
      // 非主窗口：监听主窗口心跳，超时自动接管（自愈）
      lostTimer = setInterval(function () {
        if (!isMaster && (Date.now() - lastBeat) > MASTER_TIMEOUT) {
          becomeMaster();
        }
      }, 1000);
      // 启动探测：有无主窗口
      try { ch.postMessage({ type: 'probe' }); } catch (e) {}
      setTimeout(function () {
        if (!isMaster && (Date.now() - lastBeat) > PROBE_WAIT) {
          becomeMaster();
        }
      }, PROBE_WAIT);
    } catch (e) {
      // BroadcastChannel 不可用（极老浏览器）：不强制单例
      isMaster = true;
    }
    window.addEventListener('beforeunload', function () {
      if (beatTimer) clearInterval(beatTimer);
      if (lostTimer) clearInterval(lostTimer);
      try { ch && ch.close(); } catch (e) {}
    });
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', init);
  } else {
    init();
  }
})();
