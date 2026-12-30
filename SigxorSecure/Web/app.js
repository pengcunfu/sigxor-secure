(() => {
  'use strict';

  const bridge = window.chrome && window.chrome.webview ? window.chrome.webview : null;

  const $ = (id) => document.getElementById(id);
  const els = {
    protectionTag: $('protectionTag'),
    summary: $('summary'),
    elevation: $('elevation'),
    gateway: $('gateway'),
    toggleMonitor: $('toggleMonitor'),
    scanProgressWrap: $('scanProgressWrap'),
    scanProgress: $('scanProgress'),
    scanProgressText: $('scanProgressText'),
    message: $('message'),
    dangerCount: $('dangerCount'),
    warningCount: $('warningCount'),
    trustedCount: $('trustedCount'),
    presentCount: $('presentCount'),
    autoStart: $('autoStart'),
    autoRepair: $('autoRepair'),
    notify: $('notify'),
    interval: $('interval'),
    saveSettings: $('saveSettings'),
    devicesBody: $('devicesBody'),
    bindingsBody: $('bindingsBody'),
    eventsBody: $('eventsBody'),
  };

  let snapshot = null;
  let requestSeq = 0;
  let statusPending = false;
  let busyAction = '';
  let settingsDirty = false;
  let messageTimer = 0;
  const pendingActions = new Map();

  function post(message) {
    if (bridge) {
      bridge.postMessage(message);
    }
  }

  function escapeHtml(value) {
    return String(value == null ? '' : value).replace(/[&<>"']/g, (c) => ({
      '&': '&amp;',
      '<': '&lt;',
      '>': '&gt;',
      '"': '&quot;',
      "'": '&#39;',
    }[c]));
  }

  function showMessage(text, kind) {
    if (messageTimer) {
      window.clearTimeout(messageTimer);
      messageTimer = 0;
    }
    if (!text) {
      els.message.hidden = true;
      els.message.textContent = '';
      els.message.classList.remove('error', 'success');
      return;
    }
    els.message.hidden = false;
    els.message.textContent = text;
    els.message.classList.toggle('error', kind === 'error');
    els.message.classList.toggle('success', kind === 'success');
    messageTimer = window.setTimeout(() => {
      els.message.hidden = true;
    }, 8000);
  }

  function tagClass(kind) {
    switch (kind) {
      case 'danger':
        return 'danger';
      case 'warning':
      case 'changed':
      case 'gateway':
        return 'warning';
      case 'trusted':
      case 'success':
        return 'success';
      case 'active':
        return 'active';
      default:
        return 'info';
    }
  }

  function renderTag(el, kind, text) {
    el.className = `tag tag-${tagClass(kind)}`;
    el.textContent = text || '';
  }

  function setBusy(action) {
    busyAction = action || '';
    const disabled = Boolean(busyAction);
    document.querySelectorAll('.btn').forEach((button) => {
      button.disabled = disabled;
    });
    if (disabled) {
      renderToggleButton();
    }
  }

  function renderToggleButton() {
    const monitoring = Boolean(snapshot && snapshot.monitoring);
    els.toggleMonitor.textContent = monitoring ? '停止监控' : '开启监控';
    els.toggleMonitor.className = monitoring ? 'btn btn-warning' : 'btn btn-primary';
    els.toggleMonitor.disabled = Boolean(busyAction);
  }

  function formatTime(value) {
    if (!value) return '';
    const date = new Date(value);
    if (Number.isNaN(date.getTime())) return String(value);
    return date.toLocaleString('zh-CN', { hour12: false });
  }

  function renderDevices(devices) {
    if (!devices || devices.length === 0) {
      els.devicesBody.innerHTML = '<tr><td colspan="6" class="empty">暂无数据</td></tr>';
      return;
    }
    els.devicesBody.innerHTML = devices.map((row) => {
      const tags = [];
      if (row.isGateway) tags.push('<span class="tag tag-warning">网关</span>');
      if (row.isStatic) tags.push('<span class="tag tag-success">静态</span>');
      return `<tr>
        <td class="nowrap">${escapeHtml(row.interfaceName)}</td>
        <td class="mono">${escapeHtml(row.ipAddress)}</td>
        <td class="mono">${escapeHtml(row.macAddress)}</td>
        <td><span class="tag tag-${tagClass(row.statusKind)}">${escapeHtml(row.statusText)}</span></td>
        <td class="note">${escapeHtml(row.note)}</td>
        <td class="nowrap">${tags.join('')}</td>
      </tr>`;
    }).join('');
  }

  function renderBindings(bindings) {
    if (!bindings || bindings.length === 0) {
      els.bindingsBody.innerHTML = '<tr><td colspan="5" class="empty">暂无绑定</td></tr>';
      return;
    }
    els.bindingsBody.innerHTML = bindings.map((row) => `<tr>
      <td class="nowrap">${escapeHtml(row.interfaceName)}</td>
      <td class="mono">${escapeHtml(row.ipAddress)}</td>
      <td class="mono">${escapeHtml(row.macAddress)}</td>
      <td class="nowrap">${escapeHtml(formatTime(row.boundAt))}</td>
      <td>${row.isGateway ? '<span class="tag tag-warning">是</span>' : ''}</td>
    </tr>`).join('');
  }

  function renderEvents(events) {
    if (!events || events.length === 0) {
      els.eventsBody.innerHTML = '<tr><td colspan="8" class="empty">暂无事件</td></tr>';
      return;
    }
    els.eventsBody.innerHTML = events.map((row) => `<tr>
      <td class="nowrap">${escapeHtml(row.timeText)}</td>
      <td><span class="tag tag-${tagClass(row.levelKind)}">${escapeHtml(row.levelText)}</span></td>
      <td class="nowrap">${escapeHtml(row.kind)}</td>
      <td class="nowrap">${escapeHtml(row.interfaceName)}</td>
      <td class="mono">${escapeHtml(row.ipAddress)}</td>
      <td class="mono">${escapeHtml(row.macChangeText)}</td>
      <td class="note">${escapeHtml(row.message)}</td>
      <td class="note">${escapeHtml(row.resolution)}</td>
    </tr>`).join('');
  }

  function render(next) {
    snapshot = next;
    if (!next) return;

    renderTag(els.protectionTag, next.protectionKind, next.protectionText);
    els.summary.textContent = next.summary || '';
    els.elevation.textContent = next.isElevated ? '管理员权限' : '普通权限';
    els.gateway.textContent = next.gatewaySummary || '';

    renderToggleButton();

    els.dangerCount.textContent = String(next.dangerCount || 0);
    els.warningCount.textContent = String(next.warningCount || 0);
    els.trustedCount.textContent = String(next.trustedCount || 0);
    els.presentCount.textContent = String(next.presentCount || 0);

    if (!settingsDirty) {
      els.autoStart.checked = Boolean(next.autoStart);
      els.autoRepair.checked = Boolean(next.autoRepair);
      els.notify.checked = Boolean(next.notify);
      els.interval.value = String(next.intervalSeconds || 5);
    }

    if (next.scanning) {
      els.scanProgressWrap.hidden = false;
      const percent = next.scanTotal > 0
        ? Math.round(next.scanDone * 100 / next.scanTotal)
        : 0;
      els.scanProgress.value = Math.max(0, Math.min(100, percent));
      els.scanProgressText.textContent = `${next.scanDone} / ${next.scanTotal}（${percent}%）`;
    } else {
      els.scanProgressWrap.hidden = true;
    }

    renderDevices(next.devices);
    renderBindings(next.bindings);
    renderEvents(next.events);
  }

  function requestStatus() {
    if (statusPending) return;
    statusPending = true;
    post({ type: 'status', requestId: ++requestSeq });
  }

  function runAction(action, payload) {
    if (busyAction) return Promise.resolve(null);
    const id = ++requestSeq;
    setBusy(action);
    return new Promise((resolve) => {
      pendingActions.set(id, { action, resolve });
      post({ type: 'action', requestId: id, action, ...(payload || {}) });
    });
  }

  function saveSettings() {
    const interval = Math.max(2, Math.min(60, Number(els.interval.value) || 5));
    els.interval.value = String(interval);
    void runAction('settings', {
      autoStart: els.autoStart.checked,
      autoRepair: els.autoRepair.checked,
      notify: els.notify.checked,
      intervalSeconds: interval,
    });
  }

  function handleMenuAction(action) {
    switch (action) {
      case 'refresh':
      case 'clearEvents':
      case 'bindGateways':
      case 'learnBaselines':
      case 'repairAll':
      case 'scanLan':
        void runAction(action);
        break;
      case 'exit':
        post({ type: 'exit' });
        break;
      case 'checkUpdate':
        post({ type: 'checkUpdate' });
        break;
      case 'about':
        post({ type: 'about' });
        break;
      default:
        break;
    }
  }

  // ---------- 页签 ----------
  const tabs = Array.from(document.querySelectorAll('.tab'));
  const panels = {
    devices: $('panel-devices'),
    bindings: $('panel-bindings'),
    events: $('panel-events'),
  };

  function selectTab(name) {
    tabs.forEach((tab) => tab.classList.toggle('active', tab.dataset.tab === name));
    Object.keys(panels).forEach((key) => {
      panels[key].hidden = key !== name;
    });
  }

  tabs.forEach((tab) => {
    tab.addEventListener('click', () => selectTab(tab.dataset.tab));
  });

  // ---------- 菜单 ----------
  const menus = Array.from(document.querySelectorAll('[data-menu]'));

  function closeMenus(except) {
    menus.forEach((menu) => {
      if (menu !== except) {
        menu.classList.remove('open');
        const button = menu.querySelector('.menu-button');
        if (button) button.setAttribute('aria-expanded', 'false');
      }
    });
  }

  menus.forEach((menu) => {
    const button = menu.querySelector('.menu-button');
    const popup = menu.querySelector('.menu-popup');
    if (!button || !popup) return;

    button.addEventListener('click', (event) => {
      event.stopPropagation();
      const willOpen = !menu.classList.contains('open');
      closeMenus(menu);
      menu.classList.toggle('open', willOpen);
      button.setAttribute('aria-expanded', String(willOpen));
    });

    menu.addEventListener('mouseenter', () => {
      if (menus.some((other) => other.classList.contains('open')) && !menu.classList.contains('open')) {
        closeMenus(menu);
        menu.classList.add('open');
        button.setAttribute('aria-expanded', 'true');
      }
    });

    popup.addEventListener('click', (event) => {
      const item = event.target.closest('[data-action]');
      if (!item) return;
      event.stopPropagation();
      closeMenus();
      handleMenuAction(item.dataset.action);
    });
  });

  document.addEventListener('click', () => closeMenus());
  document.addEventListener('keydown', (event) => {
    if (event.key === 'Escape') closeMenus();
  });

  // ---------- 事件绑定 ----------
  els.toggleMonitor.addEventListener('click', () => {
    const monitoring = Boolean(snapshot && snapshot.monitoring);
    void runAction(monitoring ? 'stop' : 'start');
  });

  document.querySelectorAll('.status-card [data-action]').forEach((button) => {
    button.addEventListener('click', () => void runAction(button.dataset.action));
  });

  els.saveSettings.addEventListener('click', saveSettings);

  [els.autoStart, els.autoRepair, els.notify, els.interval].forEach((input) => {
    input.addEventListener('change', () => {
      settingsDirty = true;
    });
  });

  // ---------- 与宿主通信 ----------
  if (bridge) {
    bridge.addEventListener('message', (event) => {
      const message = event.data;
      if (!message || typeof message !== 'object') return;

      switch (message.type) {
        case 'init':
          break;
        case 'statusResult':
          statusPending = false;
          render(message.snapshot || null);
          break;
        case 'actionResult': {
          const pending = pendingActions.get(message.requestId);
          if (pending) {
            pendingActions.delete(message.requestId);
            setBusy('');
            if (pending.action === 'settings' && message.ok) {
              settingsDirty = false;
            }
            if (!message.cancelled) {
              showMessage(
                message.message || (message.ok ? '完成' : '操作失败'),
                message.ok ? 'success' : 'error');
            }
            pending.resolve(message);
          }
          requestStatus();
          break;
        }
        case 'event':
          if (message.name === 'scan.done') {
            showMessage(message.message || '', message.ok ? 'success' : 'error');
            requestStatus();
          }
          break;
        default:
          break;
      }
    });
  }

  // ---------- 初始化 ----------
  post({ type: 'ready' });
  requestStatus();
  window.setInterval(requestStatus, 2000);
})();
