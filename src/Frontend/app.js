$(function () {
  const GATEWAY_URL = 'http://localhost:5100';
  const JWT_KEY = 'testbench_jwt_auth';
  const API_KEY_STORAGE = 'testbench_api_key';
  let authState = JSON.parse(localStorage.getItem(JWT_KEY) || 'null');
  let apiKey = localStorage.getItem(API_KEY_STORAGE) || '';
  $('#api-key-input').val(apiKey);

  $.ajaxSetup({
    beforeSend: function (xhr) {
      if (authState && authState.token) {
        xhr.setRequestHeader('Authorization', `Bearer ${authState.token}`);
      }
      if (apiKey) {
        xhr.setRequestHeader('X-Api-Key', apiKey);
      }
    }
  });

  $('#btn-save-apikey').on('click', function () {
    apiKey = $('#api-key-input').val().trim();
    if (apiKey) localStorage.setItem(API_KEY_STORAGE, apiKey);
    else localStorage.removeItem(API_KEY_STORAGE);
    Object.keys(SERVICES).forEach(fetchService);
  });

  function updateJwtUi() {
    if (authState && authState.token) {
      $('#jwt-status').attr('class', 'badge text-bg-success ms-auto').text(`${authState.fullName} (${authState.role})`);
      $('#btn-jwt-logout').removeClass('d-none');
    } else {
      $('#jwt-status').attr('class', 'badge text-bg-secondary ms-auto').text('Not Authenticated');
      $('#btn-jwt-logout').addClass('d-none');
    }
  }

  $('#btn-demo-admin').on('click', function () {
    $('#jwt-email').val('aria.patel@acme.io');
    $('#jwt-password').val('Password123!');
  });

  $('#btn-demo-customer').on('click', function () {
    $('#jwt-email').val('elena.vance@acme.io');
    $('#jwt-password').val('Password123!');
  });

  $('#btn-jwt-logout').on('click', function () {
    authState = null;
    localStorage.removeItem(JWT_KEY);
    updateJwtUi();
  });

  $('#jwt-login-form').on('submit', function (e) {
    e.preventDefault();
    $.ajax({
      url: `${GATEWAY_URL}/api/auth/login`,
      method: 'POST',
      contentType: 'application/json',
      data: JSON.stringify({ email: $('#jwt-email').val(), password: $('#jwt-password').val() }),
      dataType: 'json'
    })
      .done(function (data) {
        authState = data;
        localStorage.setItem(JWT_KEY, JSON.stringify(data));
        updateJwtUi();
        Object.keys(SERVICES).forEach(fetchService);
      })
      .fail(function (jqXHR) {
        $('#jwt-status').attr('class', 'badge text-bg-danger ms-auto').text(`Login failed (${jqXHR.status})`);
      });
  });

  updateJwtUi();

  const SERVICES = {
    products: { url: `${GATEWAY_URL}/api/products`, health: 'http://localhost:5001/health', label: 'Products' },
    users:    { url: `${GATEWAY_URL}/api/users`,    health: 'http://localhost:5002/health', label: 'Users' },
    orders:   { url: `${GATEWAY_URL}/api/orders`,   health: 'http://localhost:5003/health', label: 'Orders' },
    bills:    { url: `${GATEWAY_URL}/api/bills`,    health: 'http://localhost:5004/health', label: 'Bills' }
  };

  function escapeHtml(val) {
    return String(val ?? '')
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;');
  }

  function formatDate(iso) {
    if (!iso) return '—';
    return new Date(iso).toLocaleString();
  }

  function updateDiagnostics(service, status, elapsedMs, xhr) {
    const $bar = $(`#diag-${service}`);
    const statusClass = status >= 200 && status < 300 ? 'text-bg-success' : 'text-bg-danger';
    $bar.find('.diag-status').attr('class', `badge ${statusClass} diag-status`).text(status || 'ERR');
    $bar.find('.diag-time').text(`${elapsedMs} ms`);

    const source = xhr ? (xhr.getResponseHeader('X-Source') || 'N/A') : 'N/A';
    const sourceClass = source === 'Cache' ? 'text-bg-info' : (source === 'Database' ? 'text-bg-warning' : 'text-bg-secondary');
    $bar.find('.diag-source').attr('class', `badge ${sourceClass} diag-source`).text(source);

    const corrId = xhr ? (xhr.getResponseHeader('X-Correlation-ID') || '—') : '—';
    $bar.find('.diag-corr').text(corrId);
  }

  function renderTable(service, rows) {
    const $tbody = $(`#table-${service} tbody`);
    $tbody.empty();

    if (!Array.isArray(rows) || rows.length === 0) {
      $tbody.append('<tr><td colspan="7" class="text-center text-secondary py-3">No records found.</td></tr>');
      return;
    }

    rows.forEach(item => {
      let tr = '';
      if (service === 'products') {
        tr = `<tr>
          <td class="mono small text-secondary">${escapeHtml(item.id)}</td>
          <td class="fw-medium">${escapeHtml(item.name)}</td>
          <td><span class="badge text-bg-secondary">${escapeHtml(item.category)}</span></td>
          <td class="mono">$${Number(item.price).toFixed(2)}</td>
          <td class="mono">${escapeHtml(item.stockQuantity)}</td>
          <td class="small text-secondary">${formatDate(item.createdAt)}</td>
        </tr>`;
      } else if (service === 'users') {
        tr = `<tr>
          <td class="mono small text-secondary">${escapeHtml(item.id)}</td>
          <td class="fw-medium">${escapeHtml(item.fullName)}</td>
          <td>${escapeHtml(item.email)}</td>
          <td><span class="badge text-bg-primary">${escapeHtml(item.role)}</span></td>
          <td class="small text-secondary">${formatDate(item.createdAt)}</td>
        </tr>`;
      } else if (service === 'orders') {
        tr = `<tr>
          <td class="mono small text-secondary">${escapeHtml(item.id)}</td>
          <td class="fw-medium">${escapeHtml(item.customerName)}</td>
          <td>${escapeHtml(item.productName)}</td>
          <td class="mono">${escapeHtml(item.quantity)}</td>
          <td class="mono">$${Number(item.totalAmount).toFixed(2)}</td>
          <td><span class="badge text-bg-success">${escapeHtml(item.status)}</span></td>
          <td class="small text-secondary">${formatDate(item.createdAt)}</td>
        </tr>`;
      } else if (service === 'bills') {
        const badge = item.status === 'Paid' ? 'text-bg-success' : 'text-bg-warning';
        tr = `<tr>
          <td class="mono fw-semibold text-info">${escapeHtml(item.invoiceNumber)}</td>
          <td class="mono small text-secondary">${escapeHtml(item.orderId)}</td>
          <td class="fw-medium">${escapeHtml(item.customerName)}</td>
          <td class="mono">$${Number(item.amount).toFixed(2)}</td>
          <td><span class="badge ${badge}">${escapeHtml(item.status)}</span></td>
          <td class="small text-secondary">${formatDate(item.createdAt)}</td>
        </tr>`;
      }
      $tbody.append(tr);
    });
  }

  function fetchService(service) {
    const cfg = SERVICES[service];
    const $err = $(`#error-${service}`).addClass('d-none').text('');
    const started = performance.now();

    $.ajax({
      url: cfg.url,
      method: 'GET',
      dataType: 'json'
    })
      .done(function (data, _textStatus, jqXHR) {
        const elapsed = Math.round(performance.now() - started);
        updateDiagnostics(service, jqXHR.status, elapsed, jqXHR);
        renderTable(service, data);
        $(`#json-${service}`).text(JSON.stringify(data, null, 2));
      })
      .fail(function (jqXHR) {
        const elapsed = Math.round(performance.now() - started);
        updateDiagnostics(service, jqXHR.status, elapsed, jqXHR);
        $err.removeClass('d-none').text(`Request failed (${jqXHR.status}): ${jqXHR.responseText || 'Service unreachable'}`);
      });
  }

  $('.btn-fetch').on('click', function () {
    fetchService($(this).data('service'));
  });

  $('.btn-toggle-json').on('click', function () {
    const service = $(this).data('service');
    $(`#json-collapse-${service}`).collapse('toggle');
  });

  $('.quick-add-form').on('submit', function (e) {
    e.preventDefault();
    const $form = $(this);
    const service = $form.data('service');
    const cfg = SERVICES[service];
    const $err = $(`#error-${service}`).addClass('d-none').text('');

    const payload = {};
    $form.serializeArray().forEach(field => {
      payload[field.name] = field.value;
    });

    if (service === 'products') {
      payload.price = parseFloat(payload.price);
      payload.stockQuantity = parseInt(payload.stockQuantity, 10);
    } else if (service === 'orders') {
      payload.quantity = parseInt(payload.quantity, 10);
      payload.totalAmount = parseFloat(payload.totalAmount);
    } else if (service === 'bills') {
      payload.amount = parseFloat(payload.amount);
    }

    const started = performance.now();
    $.ajax({
      url: cfg.url,
      method: 'POST',
      contentType: 'application/json',
      data: JSON.stringify(payload),
      dataType: 'json'
    })
      .done(function (_data, _textStatus, jqXHR) {
        const elapsed = Math.round(performance.now() - started);
        updateDiagnostics(service, jqXHR.status, elapsed, jqXHR);
        $form[0].reset();
        if (service === 'orders') {
          $('#order-event-banner').removeClass('d-none');
        }
        fetchService(service);
      })
      .fail(function (jqXHR) {
        const elapsed = Math.round(performance.now() - started);
        updateDiagnostics(service, jqXHR.status, elapsed, jqXHR);
        $err.removeClass('d-none').text(`Validation/POST error (${jqXHR.status}): ${jqXHR.responseText || 'Request failed'}`);
      });
  });

  function jumpToBillsAndFetch() {
    const billsTab = new bootstrap.Tab(document.getElementById('tab-bills'));
    billsTab.show();
    fetchService('bills');
  }

  $('#btn-jump-bills, #btn-banner-fetch-bills').on('click', jumpToBillsAndFetch);

  function checkAllHealth() {
    const $pills = $('#health-pills').empty().append('<span class="badge text-bg-secondary">Checking...</span>');
    $.ajax({ url: `${GATEWAY_URL}/api/gateway/health-summary`, method: 'GET', timeout: 4000 })
      .done(function (items) {
        $pills.empty();
        items.forEach(item => {
          const cls = item.status === 'Healthy' ? 'text-bg-success' : 'text-bg-danger';
          $pills.append(`<span class="badge ${cls}">${escapeHtml(item.name)}: ${escapeHtml(item.status)}</span>`);
        });
      })
      .fail(function () {
        $pills.empty().append('<span class="badge text-bg-danger">Gateway: Down</span>');
      });
  }

  $('#btn-check-health').on('click', checkAllHealth);

  function loadGatewayTelemetry() {
    $('#error-gateway').addClass('d-none');
    $.ajax({ url: `${GATEWAY_URL}/api/gateway/usage`, method: 'GET' })
      .done(function (data) {
        $('#gw-total-requests').text(data.totalRequests);
        $('#gw-avg-latency').text(`${data.avgLatencyMs} ms`);
        const sb = Object.entries(data.statusBreakdown || {}).map(([k, v]) => `${k}: ${v}`).join(' | ') || '—';
        $('#gw-status-breakdown').text(sb);

        const $logs = $('#table-gwlogs tbody').empty();
        (data.recentRequests || []).forEach(r => {
          $logs.append(`<tr>
            <td class="small text-secondary">${formatDate(r.timestamp)}</td>
            <td class="mono">${escapeHtml(r.method)}</td>
            <td class="mono">${escapeHtml(r.path)}</td>
            <td class="mono">${escapeHtml(r.statusCode)}</td>
            <td class="mono">${r.durationMs} ms</td>
            <td class="small">${escapeHtml(r.caller)}</td>
            <td class="mono small text-info">${escapeHtml(r.correlationId)}</td>
          </tr>`);
        });
      })
      .fail(function (jqXHR) {
        $('#error-gateway').removeClass('d-none').text(`Gateway telemetry requires Admin JWT or Admin X-Api-Key (${jqXHR.status}).`);
      });

    $.ajax({ url: `${GATEWAY_URL}/api/gateway/keys`, method: 'GET' })
      .done(function (keys) {
        const $tbody = $('#table-apikeys tbody').empty();
        keys.forEach(k => {
          const badge = k.isActive ? '<span class="badge text-bg-success">Active</span>' : '<span class="badge text-bg-danger">Revoked</span>';
          const hmacBadge = k.requireHmac ? '<span class="badge text-bg-warning">Required</span>' : '<span class="badge text-bg-secondary">Optional</span>';
          const btn = k.isActive ? `<button class="btn btn-outline-danger btn-xs btn-revoke-key" data-id="${escapeHtml(k.id)}">Revoke</button>` : '—';
          $tbody.append(`<tr>
            <td>${escapeHtml(k.name)}</td>
            <td class="mono">${escapeHtml(k.keyPrefix)}</td>
            <td><span class="badge text-bg-primary">${escapeHtml(k.role)}</span></td>
            <td class="mono small text-info">${escapeHtml(k.scopes)}</td>
            <td class="mono small">${k.requestsToday} / ${k.dailyQuota}</td>
            <td>${hmacBadge}</td>
            <td>${badge}</td>
            <td>${btn}</td>
          </tr>`);
        });
      });
  }

  $('#btn-refresh-gateway, #tab-gateway').on('click', loadGatewayTelemetry);

  $('#create-apikey-form').on('submit', function (e) {
    e.preventDefault();
    const payload = {
      name: $(this).find('[name="name"]').val(),
      role: $(this).find('[name="role"]').val(),
      scopes: $(this).find('[name="scopes"]').val(),
      rateLimitPerMinute: parseInt($(this).find('[name="rateLimitPerMinute"]').val(), 10),
      dailyQuota: parseInt($(this).find('[name="dailyQuota"]').val(), 10),
      requireHmac: $('#chk-hmac').is(':checked')
    };
    $.ajax({
      url: `${GATEWAY_URL}/api/gateway/keys`,
      method: 'POST',
      contentType: 'application/json',
      data: JSON.stringify(payload)
    })
      .done(function (created) {
        const hmacMsg = created.hmacSecret ? ` | HMAC Secret: <strong>${escapeHtml(created.hmacSecret)}</strong>` : '';
        $('#new-apikey-banner').removeClass('d-none').html(`Secret Token (shown once): <strong>${escapeHtml(created.secretToken)}</strong>${hmacMsg}`);
        loadGatewayTelemetry();
      })
      .fail(function (jqXHR) {
        $('#error-gateway').removeClass('d-none').text(`Failed to create key (${jqXHR.status}).`);
      });
  });

  $(document).on('click', '.btn-revoke-key', function () {
    const id = $(this).data('id');
    $.ajax({ url: `${GATEWAY_URL}/api/gateway/keys/${id}`, method: 'DELETE' })
      .done(loadGatewayTelemetry);
  });

  // Initial load
  checkAllHealth();
  Object.keys(SERVICES).forEach(fetchService);
});
