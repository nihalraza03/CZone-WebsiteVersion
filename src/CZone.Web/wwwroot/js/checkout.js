(() => {
    const status = document.querySelector('#order-status');
    document.querySelector('#reload-order')?.addEventListener('click', () => location.reload());
    if (status?.dataset.pending === 'true') {
        const poll = async () => {
            try {
                const response = await fetch(status.dataset.poll, { headers: { Accept: 'application/json' } });
                if (response.redirected || response.status === 401 || response.status === 403) { location.reload(); return; }
                if (!response.ok) throw new Error('unavailable');
                const order = await response.json();
                if (!['Pending', 'Confirming'].includes(order.state)) { location.reload(); return; }
                document.querySelector('#processing-state').textContent = order.state;
                document.querySelector('#processing-message').textContent = 'Still processing the same order. No second submission is needed.';
            } catch {
                document.querySelector('#processing-message').textContent = 'The service is temporarily unavailable. This page will keep checking the same order.';
            }
            setTimeout(poll, 2000);
        };
        setTimeout(poll, 2000);
    }
    const form = document.querySelector('#checkout-form');
    if (!form) return;
    const cart = document.querySelector('#checkout-cart');
    const results = document.querySelector('#checkout-results');
    const money = value => { if (!/^\d+(\.\d{1,2})?$/.test(value)) return null; const parts = value.split('.'); return BigInt(parts[0]) * 100n + BigInt((parts[1] ?? '').padEnd(2, '0')); };
    const decimal = cents => `${cents / 100n}.${(cents % 100n).toString().padStart(2, '0')}`;
    const refresh = () => {
        let subtotal = 0n, validQuantities = true, unavailable = false;
        [...cart.rows].forEach((row, index) => {
            row.querySelector('input[type=hidden]').name = `Items[${index}].ProductId`;
            const quantity = row.querySelector('input[type=number]'); quantity.name = `Items[${index}].Quantity`;
            if (!quantity.validity.valid || !/^\d+$/.test(quantity.value)) validQuantities = false;
            else subtotal += (money(row.dataset.price) ?? 0n) * BigInt(quantity.value);
            unavailable ||= row.dataset.unavailable === 'true';
        });
        const discount = money(form.DiscountAmount.value), paid = money(form.InitialPaidAmount.value);
        const grand = discount !== null ? subtotal - discount : -1n;
        let problem = '';
        if (!form.IdempotencyKey.value || form.IdempotencyKey.value === '00000000-0000-0000-0000-000000000000') problem = 'The checkout reference is missing. Check order history before starting a new order.';
        else if (cart.rows.length === 0) problem = 'Add a product to begin.';
        else if (cart.rows.length > 100) problem = 'An order can contain up to 100 different products.';
        else if (unavailable) problem = 'Remove unavailable products from the cart before confirming.';
        else if (!validQuantities) problem = 'Enter a whole quantity of at least 1 for each product.';
        else if (discount === null) problem = 'Enter a valid discount with up to two decimal places.';
        else if (grand < 0n) problem = 'The discount cannot exceed the subtotal.';
        else if (paid === null) problem = 'Enter a valid payment with up to two decimal places.';
        else if (paid > grand) problem = 'The payment cannot exceed the grand total.';
        else if (grand > 999999999999999999n) problem = 'The order total exceeds the supported amount.';
        document.querySelector('#cart-subtotal').textContent = 'PKR ' + decimal(subtotal);
        document.querySelector('#cart-grand').textContent = grand >= 0n ? 'PKR ' + decimal(grand) : '—';
        document.querySelector('#cart-due').textContent = paid !== null && grand >= paid ? 'PKR ' + decimal(grand - paid) : '—';
        form.ExpectedGrandTotal.value = grand >= 0n ? decimal(grand) : '0.00';
        document.querySelector('#cart-count').textContent = `${cart.rows.length} products`;
        document.querySelector('#cart-empty').hidden = cart.rows.length > 0;
        document.querySelector('#cart-feedback').textContent = problem || 'Review this total before confirming.';
        document.querySelector('#confirm-checkout').disabled = !!problem;
    };
    const announce = message => { document.querySelector('#cart-announcement').textContent = message; };
    const add = button => {
        const existing = [...cart.rows].find(row => row.dataset.id === button.dataset.id);
        if (existing) { const quantity = existing.querySelector('.cart-quantity'); quantity.value = String(Number(quantity.value) + 1); refresh(); quantity.focus(); announce('Quantity increased for ' + button.dataset.name + '.'); return; }
        if (cart.rows.length >= 100) { announce('The cart already contains 100 different products.'); return; }
        const row = cart.insertRow(); row.dataset.id = button.dataset.id; row.dataset.price = button.dataset.price;
        const name = row.insertCell(); name.textContent = button.dataset.name;
        const id = document.createElement('input'); id.type = 'hidden'; id.value = button.dataset.id; name.append(id);
        const quantity = document.createElement('input'); quantity.type = 'number'; quantity.min = '1'; quantity.max = '2147483647'; quantity.value = '1'; quantity.required = true; quantity.className = 'form-control cart-quantity'; quantity.setAttribute('aria-label', 'Quantity for ' + button.dataset.name); row.insertCell().append(quantity);
        const remove = document.createElement('button'); remove.type = 'button'; remove.className = 'btn btn-outline-secondary remove-cart'; remove.textContent = 'Remove'; remove.setAttribute('aria-label', 'Remove ' + button.dataset.name); row.insertCell().append(remove);
        refresh(); quantity.focus(); announce('Added ' + button.dataset.name + ' to the cart.');
    };
    results.addEventListener('click', event => { const button = event.target.closest('.add-cart'); if (button && !button.disabled) add(button); });
    cart.addEventListener('click', event => {
        const button = event.target.closest('.remove-cart');
        if (button) {
            const row = button.closest('tr');
            const next = row.nextElementSibling?.querySelector('.cart-quantity') ?? row.previousElementSibling?.querySelector('.cart-quantity');
            const name = button.getAttribute('aria-label').replace(/^Remove /, '');
            row.remove(); refresh(); (next ?? document.querySelector('#checkout-search')).focus(); announce('Removed ' + name + ' from the cart.');
        }
    });
    form.addEventListener('input', refresh);
    window.addEventListener('pageshow', refresh);
    let searchSequence = 0, searchController;
    const search = async () => {
        const sequence = ++searchSequence;
        searchController?.abort();
        searchController = new AbortController();
        const feedback = document.querySelector('#search-feedback'); feedback.textContent = 'Searching…';
        results.setAttribute('aria-busy', 'true');
        try {
            const response = await fetch('/Checkout/Find?search=' + encodeURIComponent(document.querySelector('#checkout-search').value), { signal: searchController.signal });
            if (sequence !== searchSequence) return;
            if (response.redirected || response.status === 401 || response.status === 403) { location.reload(); return; }
            if (!response.ok) throw new Error('unavailable');
            const products = await response.json();
            if (sequence !== searchSequence) return;
            results.replaceChildren();
            for (const product of products) {
                const row = results.insertRow(); row.insertCell().textContent = product.name + ' · ' + product.sku; row.insertCell().textContent = product.price; row.insertCell().textContent = product.available;
                const button = document.createElement('button'); button.type = 'button'; button.className = 'btn btn-outline-primary add-cart'; button.textContent = 'Add'; button.disabled = !product.canOrder || product.available < 1;
                Object.assign(button.dataset, { id: product.id, name: product.name, sku: product.sku, price: product.price }); button.setAttribute('aria-label', 'Add ' + product.name); row.insertCell().append(button);
            }
            feedback.textContent = products.length ? 'Showing up to 20 matches.' : 'No matching products. Try a different name or SKU.';
        } catch (error) {
            if (sequence === searchSequence && error.name !== 'AbortError') feedback.textContent = 'Catalog search is unavailable. Previous results and your cart are kept; try again.';
        } finally {
            if (sequence === searchSequence) results.setAttribute('aria-busy', 'false');
        }
    };
    document.querySelector('#checkout-search-button').addEventListener('click', search);
    document.querySelector('#checkout-search').addEventListener('keydown', event => { if (event.key === 'Enter') { event.preventDefault(); search(); } });
    refresh();
})();
