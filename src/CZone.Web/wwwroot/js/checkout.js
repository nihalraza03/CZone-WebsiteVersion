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
        let subtotal = 0n, valid = true;
        [...cart.rows].forEach((row, index) => {
            row.querySelector('input[type=hidden]').name = `Items[${index}].ProductId`;
            const quantity = row.querySelector('input[type=number]'); quantity.name = `Items[${index}].Quantity`;
            if (!quantity.validity.valid || !/^\d+$/.test(quantity.value)) valid = false;
            else subtotal += (money(row.dataset.price) ?? 0n) * BigInt(quantity.value);
        });
        const discount = money(form.DiscountAmount.value), paid = money(form.InitialPaidAmount.value);
        const grand = discount !== null ? subtotal - discount : -1n;
        valid = valid && cart.rows.length > 0 && cart.rows.length <= 100 && discount !== null && paid !== null && grand >= 0n && paid <= grand && grand <= 999999999999999999n;
        document.querySelector('#cart-subtotal').textContent = 'PKR ' + decimal(subtotal);
        document.querySelector('#cart-grand').textContent = grand >= 0n ? 'PKR ' + decimal(grand) : '—';
        document.querySelector('#cart-due').textContent = paid !== null && grand >= paid ? 'PKR ' + decimal(grand - paid) : '—';
        form.ExpectedGrandTotal.value = grand >= 0n ? decimal(grand) : '0.00';
        document.querySelector('#cart-count').textContent = `${cart.rows.length} products`;
        document.querySelector('#cart-empty').hidden = cart.rows.length > 0;
        document.querySelector('#cart-feedback').textContent = valid ? 'Review this total before confirming.' : 'Choose products and valid quantities. Discount and payment cannot exceed the balance.';
        document.querySelector('#confirm-checkout').disabled = !valid;
    };
    const add = button => {
        const existing = [...cart.rows].find(row => row.dataset.id === button.dataset.id);
        if (existing) { const quantity = existing.querySelector('.cart-quantity'); quantity.value = String(Number(quantity.value) + 1); refresh(); return; }
        if (cart.rows.length >= 100) return;
        const row = cart.insertRow(); row.dataset.id = button.dataset.id; row.dataset.price = button.dataset.price;
        const name = row.insertCell(); name.textContent = button.dataset.name;
        const id = document.createElement('input'); id.type = 'hidden'; id.value = button.dataset.id; name.append(id);
        const quantity = document.createElement('input'); quantity.type = 'number'; quantity.min = '1'; quantity.max = '2147483647'; quantity.value = '1'; quantity.required = true; quantity.className = 'form-control cart-quantity'; quantity.setAttribute('aria-label', 'Quantity for ' + button.dataset.name); row.insertCell().append(quantity);
        const remove = document.createElement('button'); remove.type = 'button'; remove.className = 'btn btn-outline-secondary remove-cart'; remove.textContent = 'Remove'; remove.setAttribute('aria-label', 'Remove ' + button.dataset.name); row.insertCell().append(remove);
        refresh();
    };
    results.addEventListener('click', event => { const button = event.target.closest('.add-cart'); if (button && !button.disabled) add(button); });
    cart.addEventListener('click', event => { const button = event.target.closest('.remove-cart'); if (button) { button.closest('tr').remove(); refresh(); } });
    form.addEventListener('input', refresh);
    window.addEventListener('pageshow', refresh);
    const search = async () => {
        const feedback = document.querySelector('#search-feedback'); feedback.textContent = 'Searching…';
        try {
            const response = await fetch('/Checkout/Find?search=' + encodeURIComponent(document.querySelector('#checkout-search').value));
            if (response.redirected || response.status === 401 || response.status === 403) { location.reload(); return; }
            if (!response.ok) throw new Error('unavailable');
            const products = await response.json(); results.replaceChildren();
            for (const product of products) {
                const row = results.insertRow(); row.insertCell().textContent = product.name + ' · ' + product.sku; row.insertCell().textContent = product.price; row.insertCell().textContent = product.available;
                const button = document.createElement('button'); button.type = 'button'; button.className = 'btn btn-outline-primary add-cart'; button.textContent = 'Add'; button.disabled = !product.canOrder || product.available < 1;
                Object.assign(button.dataset, { id: product.id, name: product.name, sku: product.sku, price: product.price }); button.setAttribute('aria-label', 'Add ' + product.name); row.insertCell().append(button);
            }
            feedback.textContent = products.length ? 'Showing up to 20 matches.' : 'No matching products. Try a different name or SKU.';
        } catch { feedback.textContent = 'Catalog search is unavailable. Keep your cart and try again.'; }
    };
    document.querySelector('#checkout-search-button').addEventListener('click', search);
    document.querySelector('#checkout-search').addEventListener('keydown', event => { if (event.key === 'Enter') { event.preventDefault(); search(); } });
    refresh();
})();
