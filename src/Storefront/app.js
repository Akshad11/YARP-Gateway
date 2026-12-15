const GATEWAY = 'http://localhost:5100';
const AUTH_STORAGE_KEY = 'techvault_jwt_auth';

const state = {
  auth: JSON.parse(localStorage.getItem(AUTH_STORAGE_KEY) || 'null'),
  products: [],
  orders: [],
  bills: [],
  cart: [],
  selectedCategory: 'All',
  searchQuery: ''
};

const esc = (s) =>
  String(s ?? '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;');

function showToast(msg, isError = false) {
  const el = document.getElementById('toast');
  el.textContent = msg;
  el.className = `fixed bottom-5 right-5 z-50 max-w-md rounded-xl border px-4 py-3 shadow-2xl text-sm ${
    isError
      ? 'border-rose-500/40 bg-slate-900 text-rose-300'
      : 'border-emerald-500/40 bg-slate-900 text-emerald-300'
  }`;
  setTimeout(() => el.classList.add('hidden'), 4000);
}

function setAuth(authData) {
  state.auth = authData;
  if (authData) {
    localStorage.setItem(AUTH_STORAGE_KEY, JSON.stringify(authData));
  } else {
    localStorage.removeItem(AUTH_STORAGE_KEY);
  }
  renderAuthUI();
}

function renderAuthUI() {
  const badge = document.getElementById('authBadge');
  const btnOpen = document.getElementById('btnOpenAuthModal');
  const btnLogout = document.getElementById('btnLogout');

  if (state.auth && state.auth.token) {
    badge.textContent = `${state.auth.fullName} (${state.auth.role})`;
    badge.className =
      'hidden sm:inline-block text-xs px-2.5 py-1 rounded-lg bg-emerald-950/70 border border-emerald-700 text-emerald-300';
    btnOpen.classList.add('hidden');
    btnLogout.classList.remove('hidden');
  } else {
    badge.textContent = 'Signed out';
    badge.className =
      'hidden sm:inline-block text-xs px-2.5 py-1 rounded-lg bg-slate-900 border border-slate-700 text-slate-400';
    btnOpen.classList.remove('hidden');
    btnLogout.classList.add('hidden');
  }
}

async function apiFetch(path, options = {}) {
  const headers = { 'Content-Type': 'application/json', ...(options.headers || {}) };
  if (state.auth && state.auth.token) {
    headers['Authorization'] = `Bearer ${state.auth.token}`;
  }

  const res = await fetch(`${GATEWAY}${path}`, { ...options, headers });
  if (!res.ok) {
    const text = await res.text();
    if (res.status === 401) {
      throw new Error('401 Unauthorized — please sign in first.');
    }
    if (res.status === 403) {
      throw new Error('403 Forbidden — Admin role required.');
    }
    throw new Error(`${res.status}: ${text || res.statusText}`);
  }
  const data = await res.json();
  return { data, source: res.headers.get('X-Source'), corrId: res.headers.get('X-Correlation-ID') };
}

async function loadProducts() {
  const { data, source } = await apiFetch('/api/products');
  state.products = data;
  const badge = document.getElementById('cacheBadge');
  badge.textContent = `Source: ${source || 'API'}`;
  badge.className =
    source === 'Cache'
      ? 'text-xs px-2 py-0.5 rounded-full bg-cyan-950 text-cyan-300 border border-cyan-700'
      : 'text-xs px-2 py-0.5 rounded-full bg-amber-950 text-amber-300 border border-amber-700';

  renderCategories();
  renderProducts();
}

function renderCategories() {
  const categories = ['All', ...new Set(state.products.map((p) => p.category))];
  const container = document.getElementById('categoryPills');
  container.innerHTML = categories
    .map((cat) => {
      const active = state.selectedCategory === cat;
      return `<button data-cat="${esc(cat)}" class="cat-pill px-3 py-1 rounded-full text-xs font-medium border transition ${
        active
          ? 'bg-indigo-600 border-indigo-500 text-white'
          : 'bg-slate-900 border-slate-700 text-slate-300 hover:bg-slate-800'
      }">${esc(cat)}</button>`;
    })
    .join('');

  container.querySelectorAll('.cat-pill').forEach((btn) => {
    btn.addEventListener('click', () => {
      state.selectedCategory = btn.dataset.cat;
      renderCategories();
      renderProducts();
    });
  });
}

function renderProducts() {
  const filtered = state.products.filter((p) => {
    const matchCat = state.selectedCategory === 'All' || p.category === state.selectedCategory;
    const q = state.searchQuery.trim().toLowerCase();
    const matchSearch = !q || p.name.toLowerCase().includes(q) || p.category.toLowerCase().includes(q);
    return matchCat && matchSearch;
  });

  const grid = document.getElementById('productGrid');
  if (filtered.length === 0) {
    grid.innerHTML = '<div class="col-span-full text-center text-slate-500 py-10">No products match your filter.</div>';
    return;
  }

  grid.innerHTML = filtered
    .map(
      (p) => `
    <div class="rounded-2xl border border-slate-800 bg-slate-900/70 p-5 flex flex-col justify-between hover:border-indigo-500/50 transition">
      <div>
        <div class="flex items-center justify-between gap-2 mb-2">
          <span class="text-xs px-2 py-0.5 rounded-md bg-slate-800 text-indigo-300">${esc(p.category)}</span>
          <span class="text-xs text-slate-400">Stock: ${esc(p.stockQuantity)}</span>
        </div>
        <h3 class="font-semibold text-base text-slate-100">${esc(p.name)}</h3>
      </div>
      <div class="mt-5 flex items-center justify-between">
        <span class="text-xl font-bold text-white">$${Number(p.price).toFixed(2)}</span>
        <button data-id="${esc(p.id)}" class="add-to-cart px-3.5 py-1.5 rounded-lg bg-indigo-600 hover:bg-indigo-500 text-xs font-semibold text-white transition">
          Add to Cart
        </button>
      </div>
    </div>`
    )
    .join('');

  grid.querySelectorAll('.add-to-cart').forEach((btn) => {
    btn.addEventListener('click', () => addToCart(btn.dataset.id));
  });
}

function addToCart(productId) {
  const product = state.products.find((p) => p.id === productId);
  if (!product) return;
  const existing = state.cart.find((c) => c.product.id === productId);
  if (existing) {
    existing.quantity += 1;
  } else {
    state.cart.push({ product, quantity: 1 });
  }
  renderCart();
  showToast(`Added "${product.name}" to cart.`);
}

function renderCart() {
  const count = state.cart.reduce((sum, i) => sum + i.quantity, 0);
  const total = state.cart.reduce((sum, i) => sum + i.product.price * i.quantity, 0);
  document.getElementById('cartCount').textContent = count;
  document.getElementById('cartTotal').textContent = `$${total.toFixed(2)}`;
  document.getElementById('btnCheckout').disabled = count === 0;

  const container = document.getElementById('cartItems');
  if (state.cart.length === 0) {
    container.innerHTML = '<p class="text-sm text-slate-500 text-center py-8">Your cart is empty.</p>';
    return;
  }

  container.innerHTML = state.cart
    .map(
      (item, idx) => `
    <div class="flex items-center justify-between gap-3 rounded-xl border border-slate-800 bg-slate-950/70 p-3">
      <div class="min-w-0">
        <p class="text-sm font-medium truncate">${esc(item.product.name)}</p>
        <p class="text-xs text-slate-400">$${Number(item.product.price).toFixed(2)} &times; ${item.quantity}</p>
      </div>
      <div class="flex items-center gap-1.5">
        <button data-idx="${idx}" data-delta="-1" class="cart-qty px-2 py-0.5 rounded bg-slate-800 hover:bg-slate-700 text-xs">-</button>
        <span class="text-xs w-5 text-center">${item.quantity}</span>
        <button data-idx="${idx}" data-delta="1" class="cart-qty px-2 py-0.5 rounded bg-slate-800 hover:bg-slate-700 text-xs">+</button>
      </div>
    </div>`
    )
    .join('');

  container.querySelectorAll('.cart-qty').forEach((btn) => {
    btn.addEventListener('click', () => {
      const idx = Number(btn.dataset.idx);
      const delta = Number(btn.dataset.delta);
      state.cart[idx].quantity += delta;
      if (state.cart[idx].quantity <= 0) state.cart.splice(idx, 1);
      renderCart();
    });
  });
}

async function checkout() {
  if (!state.auth || !state.auth.token) {
    document.getElementById('authModal').classList.remove('hidden');
    showToast('Please sign in to place an order.', true);
    return;
  }

  try {
    for (const item of state.cart) {
      await apiFetch('/api/orders', {
        method: 'POST',
        body: JSON.stringify({
          userId: state.auth.userId,
          customerName: state.auth.fullName,
          productName: item.product.name,
          quantity: item.quantity,
          totalAmount: Number((item.product.price * item.quantity).toFixed(2))
        })
      });
    }
    state.cart = [];
    renderCart();
    document.getElementById('cartDrawer').classList.add('hidden');
    showToast('Order placed! RabbitMQ is generating your invoice...');
    await loadOrders();
    setTimeout(loadBills, 1500);
  } catch (err) {
    showToast(`Checkout failed: ${err.message}`, true);
  }
}

async function loadOrders() {
  const list = document.getElementById('ordersList');
  if (!state.auth || !state.auth.token) {
    list.innerHTML = '<p class="text-sm text-slate-500 py-4 text-center">Sign in to view orders (JWT required).</p>';
    return;
  }
  const { data } = await apiFetch('/api/orders');
  state.orders = data;
  list.innerHTML = data
    .map(
      (o) => `
    <div class="rounded-xl border border-slate-800 bg-slate-950/60 p-3 flex items-center justify-between gap-3">
      <div class="min-w-0">
        <p class="text-sm font-medium truncate">${esc(o.productName)} <span class="text-slate-400">&times;${o.quantity}</span></p>
        <p class="text-xs text-slate-400">${esc(o.customerName)} &bull; ${new Date(o.createdAt).toLocaleString()}</p>
      </div>
      <div class="text-right shrink-0">
        <p class="text-sm font-semibold text-white">$${Number(o.totalAmount).toFixed(2)}</p>
        <span class="text-[11px] px-2 py-0.5 rounded-full bg-emerald-950 text-emerald-300 border border-emerald-800">${esc(o.status)}</span>
      </div>
    </div>`
    )
    .join('');
}

async function loadBills() {
  const list = document.getElementById('billsList');
  if (!state.auth || !state.auth.token) {
    list.innerHTML = '<p class="text-sm text-slate-500 py-4 text-center">Sign in to view invoices (JWT required).</p>';
    return;
  }
  const { data } = await apiFetch('/api/bills');
  state.bills = data;
  list.innerHTML = data
    .map((b) => {
      const isPaid = b.status === 'Paid';
      return `
      <div class="rounded-xl border border-slate-800 bg-slate-950/60 p-3 flex items-center justify-between gap-3">
        <div class="min-w-0">
          <p class="text-sm font-mono font-semibold text-indigo-300">${esc(b.invoiceNumber)}</p>
          <p class="text-xs text-slate-400">${esc(b.customerName)} &bull; ${new Date(b.createdAt).toLocaleString()}</p>
        </div>
        <div class="text-right shrink-0">
          <p class="text-sm font-semibold text-white">$${Number(b.amount).toFixed(2)}</p>
          <span class="text-[11px] px-2 py-0.5 rounded-full border ${
            isPaid
              ? 'bg-emerald-950 text-emerald-300 border-emerald-800'
              : 'bg-amber-950 text-amber-300 border-amber-800'
          }">${esc(b.status)}</span>
        </div>
      </div>`;
    })
    .join('');
}

// Event Listeners
document.getElementById('searchInput').addEventListener('input', (e) => {
  state.searchQuery = e.target.value;
  renderProducts();
});
document.getElementById('btnRefreshProducts').addEventListener('click', loadProducts);
document.getElementById('btnRefreshOrders').addEventListener('click', loadOrders);
document.getElementById('btnRefreshBills').addEventListener('click', loadBills);

document.getElementById('btnOpenCart').addEventListener('click', () => document.getElementById('cartDrawer').classList.remove('hidden'));
document.getElementById('btnCloseCart').addEventListener('click', () => document.getElementById('cartDrawer').classList.add('hidden'));
document.getElementById('cartBackdrop').addEventListener('click', () => document.getElementById('cartDrawer').classList.add('hidden'));
document.getElementById('btnCheckout').addEventListener('click', checkout);

document.getElementById('btnOpenProductModal').addEventListener('click', () => document.getElementById('productModal').classList.remove('hidden'));
document.getElementById('btnCloseProductModal').addEventListener('click', () => document.getElementById('productModal').classList.add('hidden'));
document.getElementById('productForm').addEventListener('submit', async (e) => {
  e.preventDefault();
  const fd = new FormData(e.target);
  try {
    await apiFetch('/api/products', {
      method: 'POST',
      body: JSON.stringify({
        name: fd.get('name'),
        category: fd.get('category'),
        price: parseFloat(fd.get('price')),
        stockQuantity: parseInt(fd.get('stockQuantity'), 10)
      })
    });
    e.target.reset();
    document.getElementById('productModal').classList.add('hidden');
    showToast('Product created & Redis cache invalidated.');
    await loadProducts();
  } catch (err) {
    showToast(`Error: ${err.message}`, true);
  }
});

// Auth modal handlers
document.getElementById('btnOpenAuthModal').addEventListener('click', () => document.getElementById('authModal').classList.remove('hidden'));
document.getElementById('btnCloseAuthModal').addEventListener('click', () => document.getElementById('authModal').classList.add('hidden'));
document.getElementById('btnLogout').addEventListener('click', () => {
  setAuth(null);
  loadOrders();
  loadBills();
  showToast('Signed out.');
});

document.getElementById('btnDemoCustomer').addEventListener('click', () => {
  document.getElementById('loginEmail').value = 'elena.vance@acme.io';
  document.getElementById('loginPassword').value = 'Password123!';
});
document.getElementById('btnDemoAdmin').addEventListener('click', () => {
  document.getElementById('loginEmail').value = 'aria.patel@acme.io';
  document.getElementById('loginPassword').value = 'Password123!';
});

document.getElementById('loginForm').addEventListener('submit', async (e) => {
  e.preventDefault();
  const fd = new FormData(e.target);
  try {
    const { data } = await apiFetch('/api/auth/login', {
      method: 'POST',
      body: JSON.stringify({ email: fd.get('email'), password: fd.get('password') })
    });
    setAuth(data);
    document.getElementById('authModal').classList.add('hidden');
    showToast(`Signed in as ${data.fullName} (${data.role}).`);
    await Promise.all([loadOrders(), loadBills()]);
  } catch (err) {
    showToast(`Login failed: ${err.message}`, true);
  }
});

document.getElementById('registerForm').addEventListener('submit', async (e) => {
  e.preventDefault();
  const fd = new FormData(e.target);
  try {
    const { data } = await apiFetch('/api/auth/register', {
      method: 'POST',
      body: JSON.stringify({
        fullName: fd.get('fullName'),
        email: fd.get('email'),
        password: fd.get('password')
      })
    });
    setAuth(data);
    e.target.reset();
    document.getElementById('authModal').classList.add('hidden');
    showToast(`Welcome, ${data.fullName}!`);
    await Promise.all([loadOrders(), loadBills()]);
  } catch (err) {
    showToast(`Registration failed: ${err.message}`, true);
  }
});

// Boot
renderAuthUI();
Promise.all([loadProducts(), loadOrders(), loadBills()]).catch((err) => {
  showToast(`Failed to connect to API Gateway (:5100): ${err.message}`, true);
});
