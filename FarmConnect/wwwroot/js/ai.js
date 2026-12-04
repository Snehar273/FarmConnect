(function() {
    var $ = function(s, r) { return (r || document).querySelector(s); };
    var $$ = function(s, r) { return Array.prototype.slice.call((r || document).querySelectorAll(s)); };
    var reduce = matchMedia('(prefers-reduced-motion: reduce)').matches;

    // ---- advisor form
    var form = $('[data-advise]');
    if (form) {
        var qty = $('[data-qty] input', form);
        var clamp = function(v) { return Math.min(100000, Math.max(1, v)); };
        $$('[data-d]', form).forEach(function(b) {
            b.addEventListener('click', function() { qty.value = clamp((parseFloat(qty.value) || 0) + parseFloat(b.getAttribute('data-d'))); });
        });
        $$('[data-set]', form).forEach(function(b) { b.addEventListener('click', function() { qty.value = b.getAttribute('data-set'); }); });
        form.addEventListener('submit', function() {
            var load = $('[data-load]'),
                go = $('.ai-go', form),
                old = $('#result');
            if (old) old.hidden = true;
            if (load) {
                load.hidden = false;
                load.scrollIntoView({ block: 'center', behavior: reduce ? 'auto' : 'smooth' });
            }
            if (go) go.disabled = true;
        });
        // coming back with the browser Back button
        addEventListener('pageshow', function(e) {
            if (!e.persisted) return;
            var load = $('[data-load]'),
                go = $('.ai-go', form),
                old = $('#result');
            if (load) load.hidden = true;
            if (go) go.disabled = false;
            if (old) old.hidden = false;
        });
        var res = $('#result');
        if (res) setTimeout(function() { res.scrollIntoView({ behavior: reduce ? 'auto' : 'smooth' }); }, 250);
    }

    // ---- confirmation dialogs
    $$('[data-open-dialog]').forEach(function(b) {
        b.addEventListener('click', function() { var d = document.getElementById(b.getAttribute('data-open-dialog')); if (d) d.showModal(); });
    });
    $$('[data-close-dialog]').forEach(function(b) { b.addEventListener('click', function() { b.closest('dialog').close(); }); });
    $$('form[data-ask]').forEach(function(f) {
        f.addEventListener('submit', function(e) { if (!confirm(f.getAttribute('data-ask'))) e.preventDefault(); });
    });

    // ---- help chat (all text is inserted with textContent, never as HTML)
    var chat = $('[data-chat]');
    if (!chat) return;
    var box = $('[data-msgs]', chat),
        f = $('[data-chat-form]', chat),
        input = $('input[type=text]', f),
        send = $('button', f);
    var token = $('input[name=__RequestVerificationToken]', f).value,
        busy = false;
    var add = function(who, text, cls) {
        var m = document.createElement('div');
        m.className = 'ai-msg ' + who + (cls ? ' ' + cls : '');
        var av = document.createElement('span');
        av.className = 'av';
        av.textContent = who === 'me' ? '🧑‍🌾' : '🤖';
        var bb = document.createElement('div');
        bb.className = 'bb';
        bb.textContent = text;
        m.appendChild(av);
        m.appendChild(bb);
        box.appendChild(m);
        box.scrollTop = box.scrollHeight;
        return { row: m, bubble: bb };
    };
    var ask = function(q) {
        q = (q || '').trim();
        if (!q || busy) return;
        busy = true;
        send.disabled = true;
        add('me', q);
        input.value = '';
        var wait = add('bot', '');
        var dots = document.createElement('span');
        dots.className = 'ai-dots';
        for (var i = 0; i < 3; i++) dots.appendChild(document.createElement('i'));
        wait.bubble.appendChild(dots);
        fetch(chat.getAttribute('data-url'), {
                method: 'POST',
                credentials: 'same-origin',
                headers: { 'Content-Type': 'application/json', Accept: 'application/json', RequestVerificationToken: token },
                body: JSON.stringify({ question: q })
            }).then(function(r) { if (!r.ok) throw new Error(r.status === 429 ? 'slow' : 'bad'); return r.json(); })
            .then(function(d) {
                wait.row.remove();
                var m = add('bot', d.answer, d.found ? '' : 'miss');
                if (d.sources && d.sources.length) {
                    var s = document.createElement('div');
                    s.className = 'ai-src';
                    d.sources.forEach(function(x) {
                        var c = document.createElement('span');
                        c.textContent = (d.mode === 'general' ? '🌐 ' : '📄 ') + x.document;
                        c.title = x.section;
                        s.appendChild(c);
                    });
                    m.bubble.appendChild(s);
                }
                box.scrollTop = box.scrollHeight;
            })
            .catch(function(e) {
                wait.row.remove();
                add('bot', e.message === 'slow' ? 'Too many questions. Please wait a minute.' : 'Something went wrong. Please try again.', 'miss');
            })
            .then(function() {
                busy = false;
                send.disabled = false;
            });
    };
    f.addEventListener('submit', function(e) {
        e.preventDefault();
        ask(input.value);
    });
    $$('[data-ask-q]').forEach(function(b) {
        b.addEventListener('click', function() {
            ask(b.getAttribute('data-ask-q'));
            chat.scrollIntoView({ block: 'nearest', behavior: reduce ? 'auto' : 'smooth' });
        });
    });
})();