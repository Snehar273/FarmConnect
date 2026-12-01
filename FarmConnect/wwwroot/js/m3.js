(function() {
    var $ = function(s, r) { return (r || document).querySelector(s); };
    var $$ = function(s, r) { return Array.prototype.slice.call((r || document).querySelectorAll(s)); };
    var inr = function(v) { return Number(v || 0).toLocaleString('en-IN', { minimumFractionDigits: 2, maximumFractionDigits: 2 }); };

    // countdowns
    var cds = $$('.cd');
    var tick = function() {
        var now = Date.now();
        cds.forEach(function(el) {
            var end = Date.parse(el.getAttribute('data-end'));
            if (isNaN(end)) return;
            var s = Math.floor((end - now) / 1000);
            if (s <= 0) {
                el.textContent = 'Closed';
                el.classList.remove('soon');
                el.classList.add('done');
                return;
            }
            var d = Math.floor(s / 86400),
                h = Math.floor(s % 86400 / 3600),
                m = Math.floor(s % 3600 / 60),
                sec = s % 60;
            el.textContent = (d > 0 ? d + 'd ' : '') + (d > 0 || h > 0 ? h + 'h ' : '') + m + 'm' + (d > 0 ? '' : ' ' + sec + 's');
            el.classList.toggle('soon', s < 3600);
        });
    };
    if (cds.length) {
        tick();
        setInterval(tick, 1000);
    }

    // bid form: live total and plain-language checks (the server checks everything again)
    $$('[data-bid]').forEach(function(f) {
        var amt = $('[name=amount]', f),
            qty = $('[name=quantity]', f),
            sum = $('.bsum', f),
            msg = $('.bmsg', f),
            btn = $('button[type=submit]', f);
        var min = +f.getAttribute('data-minbid'),
            mq = +f.getAttribute('data-minqty'),
            xq = +f.getAttribute('data-maxqty'),
            lp = +f.getAttribute('data-list'),
            u = f.getAttribute('data-unit');
        var upd = function() {
            var a = parseFloat(amt.value) || 0,
                q = parseFloat(qty.value) || 0,
                err = '';
            if (a < min) err = 'The lowest offer allowed is ₹' + min;
            else if (a > lp * 10) err = 'That price looks too high.';
            else if (q < mq) err = 'The smallest order is ' + mq + ' ' + u;
            else if (q > xq) err = 'Only ' + xq + ' ' + u + ' is available';
            var diff = lp > 0 && a > 0 ? Math.abs((a - lp) / lp * 100).toFixed(0) + '% ' + (a >= lp ? 'above' : 'below') + ' the listed price' : '';
            sum.innerHTML = 'Your offer total: <b>₹' + inr(a * q) + '</b> ' + (diff ? '<span class="vs">' + diff + '</span>' : '');
            msg.textContent = err || '✓ Looks good. The farmer will review your offer.';
            msg.className = 'bmsg ' + (err ? 'bad' : 'ok');
            btn.disabled = !!err;
        };
        amt.addEventListener('input', upd);
        qty.addEventListener('input', upd);
        upd();
    });

    // ask before accepting, rejecting or closing
    document.addEventListener('submit', function(e) {
        var c = e.target.getAttribute && e.target.getAttribute('data-confirm');
        if (c && !window.confirm(c)) e.preventDefault();
    });

    // quick closing-time buttons on the bidding settings page
    $$('[data-addh]').forEach(function(b) {
        b.addEventListener('click', function() {
            var end = $('#be');
            if (!end) return;
            var d = new Date(Date.now() + (+b.getAttribute('data-addh')) * 3600000),
                p = function(n) { return (n < 10 ? '0' : '') + n; };
            end.value = d.getFullYear() + '-' + p(d.getMonth() + 1) + '-' + p(d.getDate()) + 'T' + p(d.getHours()) + ':' + p(d.getMinutes());
        });
    });

    // login: "what will I see" role picker
    var picks = $$('[data-rolepick]'),
        hint = $('#roleHint');
    picks.forEach(function(b) {
        b.addEventListener('click', function() {
            picks.forEach(function(x) { x.setAttribute('aria-pressed', String(x === b)); });
            if (hint) {
                hint.textContent = b.getAttribute('data-hint');
                hint.style.animation = 'none';
                void hint.offsetWidth;
                hint.style.animation = '';
            }
        });
    });
})();



/* ===== M3 visual upgrade ===== */
(function() {
    var $ = function(s, r) { return (r || document).querySelector(s); };
    var $$ = function(s, r) { return Array.prototype.slice.call((r || document).querySelectorAll(s)); };
    var reduce = matchMedia('(prefers-reduced-motion: reduce)').matches;
    var n0 = function(v) { return Number(v || 0).toLocaleString('en-IN', { maximumFractionDigits: 0 }); };

    window.fcBurst = function() {
        if (reduce) return;
        var em = ['🎉', '✨', '🌾', '🍅', '🥕', '🌽'];
        for (var i = 0; i < 18; i++) {
            var s = document.createElement('span');
            s.className = 'cf';
            s.textContent = em[i % em.length];
            var a = Math.random() * Math.PI * 2,
                r = 120 + Math.random() * 220;
            s.style.setProperty('--x', Math.cos(a) * r + 'px');
            s.style.setProperty('--y', (Math.sin(a) * r - 80) + 'px');
            s.style.setProperty('--r', (Math.random() * 540 - 270) + 'deg');
            document.body.appendChild(s);
            (function(n) { setTimeout(function() { n.remove(); }, 1600); })(s);
        }
    };

    // spotlight on new cards, confetti when something good just happened
    $$('.bidcard,.bl,.bidp,.nitem,.bk,.pc,.sysc,.rq,.ai,.linkbox').forEach(function(e) { e.classList.add('glowc'); });
    var toast = $('.toast-fc:not(.bad)');
    if (toast && /accepted|order .* (placed|created)|placed successfully/i.test(toast.textContent)) setTimeout(window.fcBurst, 400);

    // time bars
    var tbs = $$('.tbar');
    var tb = function() {
        var now = Date.now();
        tbs.forEach(function(el) {
            var s = Date.parse(el.getAttribute('data-start')),
                e = Date.parse(el.getAttribute('data-end'));
            if (isNaN(s) || isNaN(e) || e <= s) return;
            var f = Math.max(0, Math.min(1, (e - now) / (e - s))),
                i = el.firstElementChild;
            if (i) i.style.width = (f * 100) + '%';
        });
    };
    if (tbs.length) {
        tb();
        setInterval(tb, 1000);
    }

    // bid form: price meter
    $$('[data-bid]').forEach(function(f) {
        var amt = $('[name=amount]', f),
            m = $('.pmeter b', f);
        if (!amt || !m) return;
        var min = +f.getAttribute('data-minbid'),
            lp = +f.getAttribute('data-list'),
            max = Math.max(lp * 1.25, min + 1);
        var u = function() {
            var a = parseFloat(amt.value) || min,
                p = Math.max(0, Math.min(1, (a - min) / (max - min)));
            m.style.left = (p * 100) + '%';
        };
        amt.addEventListener('input', u);
        u();
    });

    // setup page live preview
    var sp = $('#sp'),
        be = $('#be'),
        pvp = $('#pvp'),
        pvc = $('#pvc');
    if (sp && be && pvp && pvc) {
        var up = function() {
            pvp.textContent = '₹' + (sp.value || 0);
            if (be.value) {
                var d = new Date(be.value),
                    diff = d - Date.now(),
                    h = Math.max(0, Math.round(diff / 3600000));
                pvc.textContent = d.toLocaleString('en-IN', { day: '2-digit', month: 'short', hour: '2-digit', minute: '2-digit' }) + ' (' + (h >= 48 ? Math.round(h / 24) + ' days' : h + ' h') + ')';
            }
        };
        sp.addEventListener('input', up);
        be.addEventListener('input', up);
        $$('[data-addh]').forEach(function(b) { b.addEventListener('click', function() { setTimeout(up, 0); }); });
        up();
    }

    // copy buttons
    $$('[data-copy]').forEach(function(b) {
        b.addEventListener('click', function() {
            var t = $(b.getAttribute('data-copy'));
            if (!t) return;
            var txt = t.value || t.textContent;
            var done = function() {
                var o = b.textContent;
                b.textContent = '✓ Copied';
                setTimeout(function() { b.textContent = o; }, 1500);
            };
            if (navigator.clipboard) navigator.clipboard.writeText(txt).then(done);
            else {
                if (t.select) t.select();
                document.execCommand('copy');
                done();
            }
        });
    });

    // logistics map: highlight a route when its booking is hovered
    var map = $('.rflow');
    if (map) {
        if (reduce && map.pauseAnimations) map.pauseAnimations();
        $$('.bk[data-rt]').forEach(function(row) {
            var id = row.getAttribute('data-rt'),
                set = function(on) {
                    map.classList.toggle('dim', on);
                    $$('.rf-r', map).forEach(function(g) { g.classList.toggle('hl', on && g.getAttribute('data-rt') === id); });
                };
            ['mouseenter', 'focus'].forEach(function(e) { row.addEventListener(e, function() { set(true); }); });
            ['mouseleave', 'blur'].forEach(function(e) { row.addEventListener(e, function() { set(false); }); });
        });
    }

    // audit trail filter
    $$('[data-afilter]').forEach(function(box) {
        var chips = $$('.fchips button', box),
            items = $$('.ai', box),
            q = $('input[type=search]', box),
            none = $('.fnone', box),
            cur = 'all';
        var ap = function() {
            var t = (q.value || '').toLowerCase().trim(),
                n = 0;
            items.forEach(function(i) {
                var ok = (cur === 'all' || i.getAttribute('data-cat') === cur) && (!t || i.textContent.toLowerCase().indexOf(t) > -1);
                i.hidden = !ok;
                if (ok) n++;
            });
            if (none) none.hidden = n > 0 || !items.length;
        };
        chips.forEach(function(b) {
            b.addEventListener('click', function() {
                cur = b.getAttribute('data-f');
                chips.forEach(function(x) { x.classList.toggle('on', x === b); });
                ap();
            });
        });
        if (q) q.addEventListener('input', ap);
    });

    // ---------- How FarmConnect works ----------
    var how = document.getElementById('how');
    if (how) {
        var V = {
            form: function() { return '<div class="vz-form"><i style="--k:0;--wd:90%"></i><i style="--k:1;--wd:70%"></i><i style="--k:2;--wd:80%"></i><b>SIGN UP</b></div>'; },
            crates: function() { var h = '<div class="vz-crates">'; for (var i = 0; i < 6; i++) h += '<span style="--k:' + i + '">🍅</span>'; return h + '<em>500 kg · ₹25 per kg</em></div>'; },
            chart: function() { return '<svg class="vz-chart" viewBox="0 0 220 110"><polyline points="5,85 40,70 75,78 110,45 145,55 180,25 215,15"/><circle cx="215" cy="15" r="6"/></svg><em class="vz-cap">Price over the last days</em>'; },
            cards: function() { return '<div class="vz-offers"><div style="--k:0">🔔 New order · ₹2,500<span class="pb">Accept</span></div><div style="--k:1">🔨 Offer · ₹28 per kg<span class="pb">Accept</span></div></div>'; },
            coins: function() { var h = '<div class="vz-coins"><em>₹ 7,400</em>'; for (var i = 0; i < 5; i++) h += '<span style="--k:' + i + '">💰</span>'; return h + '</div>'; },
            search: function() { return '<div class="vz-search"><div>🔍 <span class="vz-type">tomato</span></div><div class="vz-chips"><span style="--k:0">Grade A</span><span style="--k:1">Erode</span><span style="--k:2">Under ₹30</span></div></div>'; },
            stepper: function() { return '<div class="vz-step"><span>−</span><div class="vz-num"><b>50 kg</b><b>100 kg</b><b>150 kg</b></div><span>+</span></div>'; },
            timeline: function() { return '<div><div class="vz-tl"><span style="--k:0"></span><i></i><span style="--k:1"></span><i></i><span style="--k:2"></span><i></i><span style="--k:3"></span></div><div class="vz-tlc"><b>Placed</b><b>Transport</b><b>Accepted</b><b>Done</b></div></div>'; },
            truck: function() { return '<div class="vz-road"><em>🚚</em></div>'; }
        };
        var D = {
            farmer: [
                { e: '📝', t: 'Sign up', s: 'Create a free account and choose “I am a farmer”. Add your city and mobile number.', v: 'form', l: ['Takes about a minute', 'You only ever see your own produce and orders'], cta: 'f' },
                { e: '🧺', t: 'Add produce', s: 'Pick the crop, quantity, smallest order and price. A photo helps buyers trust you.', v: 'crates', l: ['Stock can never go below zero', 'Grade A, B or C'] },
                { e: '🔔', t: 'Answer new orders', s: 'You get a notification. Accept or decline within 24 hours. If you decline, choose a reason.', v: 'cards', l: ['No reply in 24 hours closes the order', 'Declining returns the stock'] },
                { e: '📦', t: 'Hand over the goods', s: 'After you accept, a vehicle is arranged. Give the goods to the driver and press “I handed over the goods”.', v: 'truck', l: ['No vehicle? Choose “I will deliver myself”', 'You see the buyer’s phone number only after accepting'] },
                { e: '💰', t: 'Get paid', s: 'The buyer confirms receipt and pays you directly (cash or UPI). The sale then appears in Earnings.', v: 'coins', l: ['FarmConnect does not hold your money', 'If the buyer forgets, it confirms itself after 3 days'], cta: 'm' }
            ],
            buyer: [
                { e: '📝', t: 'Sign up', s: 'Create a free account and add your city. Goods are delivered there.', v: 'form', l: ['Your city is used to find transport', 'Passwords are never stored in plain text'], cta: 'b' },
                { e: '🔍', t: 'Find produce', s: 'Search by name, then narrow by grade, place and price.', v: 'search', l: ['Every card shows harvest date and stock', 'Sort low to high'] },
                { e: '🛒', t: 'Place an order', s: 'Pick a quantity and press Place order. Or send your own offer if you see “Bids open”.', v: 'stepper', l: ['The smallest order is checked for you', 'Nothing is charged yet'] },
                { e: '⏳', t: 'Farmer confirms', s: 'The farmer has 24 hours to accept. You are notified either way.', v: 'timeline', l: ['Declined or no reply: stock returns, nothing is due', 'After acceptance you see the farmer’s phone number'] },
                { e: '🏠', t: 'Receive and pay', s: 'When the goods arrive press “I received the goods” and pay the farmer directly.', v: 'truck', l: ['Cash or UPI straight to the farmer', 'Any problem? Call the farmer from the order page'], cta: 'm' }
            ]
        };
        var role = 'farmer',
            idx = 0,
            timer = null,
            hold = false;
        var track = $('.hw-steps', how),
            lineI = $('.hw-line i', how),
            vis = $('.hw-vis', how),
            txt = $('.hw-txt', how),
            cta = $('.hw-cta', how);
        var render = function() {
            var st = D[role];
            track.innerHTML = '';
            st.forEach(function(x, i) {
                var b = document.createElement('button');
                b.type = 'button';
                b.className = 'hw-step';
                b.innerHTML = '<span class="hw-ic">' + x.e + '</span><b>' + x.t + '</b>';
                b.addEventListener('click', function() { go(i, true); });
                track.appendChild(b);
            });
            go(0, false);
        };
        var go = function(i, user) {
            var st = D[role],
                x = st[i];
            idx = i;
            $$('.hw-step', how).forEach(function(b, k) {
                b.classList.toggle('on', k === i);
                b.classList.toggle('done', k < i);
            });
            lineI.parentNode.style.setProperty('--p', (i / (st.length - 1) * 100) + '%');
            lineI.parentNode.firstElementChild.style.width = (i / (st.length - 1) * 100) + '%';
            vis.innerHTML = V[x.v]();
            $('.hw-n', how).textContent = 'STEP ' + (i + 1) + ' OF ' + st.length;
            $('h3', txt).textContent = x.t;
            $('p', txt).textContent = x.s;
            $('ul', txt).innerHTML = x.l.map(function(l) { return '<li>' + l + '</li>'; }).join('');
            if (x.cta) {
                cta.hidden = false;
                cta.href = x.cta === 'f' ? how.getAttribute('data-reg-f') : x.cta === 'b' ? how.getAttribute('data-reg-b') : how.getAttribute('data-market');
                cta.textContent = x.cta === 'm' ? 'Open the marketplace →' : 'Sign up free →';
            } else cta.hidden = true;
            txt.classList.remove('swap');
            void txt.offsetWidth;
            txt.classList.add('swap');
            if (user) start();
        };
        var start = function() {
            clearInterval(timer);
            if (reduce) return;
            timer = setInterval(function() {
                if (hold || document.hidden) return;
                go((idx + 1) % D[role].length, false);
            }, 4800);
        };
        $$('[data-hw]', how).forEach(function(b) {
            b.addEventListener('click', function() {
                role = b.getAttribute('data-hw');
                $$('[data-hw]', how).forEach(function(x) {
                    x.classList.toggle('on', x === b);
                    x.setAttribute('aria-pressed', String(x === b));
                });
                render();
                start();
            });
        });
        how.addEventListener('mouseenter', function() { hold = true; });
        how.addEventListener('mouseleave', function() { hold = false; });
        how.addEventListener('focusin', function() { hold = true; });
        how.addEventListener('focusout', function() { hold = false; });
        $$('.gl', how).forEach(function(g) {
            g.addEventListener('click', function() {
                var d = $('#gdef', how);
                $$('.gl', how).forEach(function(x) { x.classList.toggle('on', x === g); });
                d.textContent = g.textContent + ': ' + g.getAttribute('data-def');
                d.classList.remove('swap');
                void d.offsetWidth;
                d.classList.add('swap');
            });
        });
        render();
        start();
    }

    // ---------- Try an order, risk free ----------
    var s = document.getElementById('osim');
    if (s) {
        var MIN = 50,
            STOCK = 500,
            PRICE = 25,
            CR = 50,
            stock = STOCK,
            busy = false,
            timers = [];
        var rg = $('#osq', s),
            vEl = $('#osv', s),
            tEl = $('#ost', s),
            box = $('.os-stock', s),
            say = $('#ossay', s),
            go = $('#osgo', s),
            rst = $('#osrst', s);
        var nodes = $$('.os-pipe li', s),
            line = $('.os-line', s),
            road = $('.os-road', s),
            crates = [];
        var ck = { min: $('[data-c=min]', s), stock: $('[data-c=stock]', s), price: $('[data-c=price]', s) };
        for (var i = 0; i < 10; i++) {
            var c = document.createElement('span');
            c.className = 'cr';
            c.textContent = '📦';
            box.appendChild(c);
            crates.push(c);
        }
        var render = function() {
            var q = +rg.value,
                okMin = q >= MIN,
                okSt = q <= stock,
                ok = q > 0 && okMin && okSt;
            vEl.textContent = q;
            tEl.textContent = '₹' + n0(q * PRICE);
            var left = Math.round(stock / CR),
                want = Math.max(1, Math.round(q / CR));
            crates.forEach(function(c, k) {
                var gone = k >= left,
                    pick = !gone && q > 0 && k >= left - want;
                c.classList.toggle('gone', gone && !c.classList.contains('fly'));
                c.classList.toggle('sel', pick && ok);
                c.classList.toggle('bad', pick && !ok);
            });
            ck.min.textContent = okMin ? '✅ At least the smallest order (' + MIN + ' kg)' : '❌ Below the smallest order (' + MIN + ' kg)';
            ck.min.classList.toggle('bad', !okMin);
            ck.stock.textContent = okSt ? '✅ Enough stock (' + stock + ' kg available)' : '❌ Only ' + stock + ' kg is left';
            ck.stock.classList.toggle('bad', !okSt);
            ck.price.textContent = '🔒 Price is locked at ₹' + PRICE + ' per kg';
            if (!busy) say.textContent = stock === 0 ? 'Sold out. The listing now shows “Sold Out”.' : ok ? 'Looks good. Press “Place sample order” to watch what happens.' : 'Change the quantity until both checks are green.';
            go.disabled = !ok || busy;
        };
        var play = function() {
            var q = +rg.value;
            if (busy || q < MIN || q > stock) return;
            busy = true;
            go.disabled = true;
            var d = reduce ? 0 : 900,
                labels = ['Checking the smallest order and stock…', 'Reserving ' + q + ' kg so nobody else can buy it…', 'Saving the “order placed” event with your order…', 'Matching a transport partner…', 'The farmer is told and can accept.'];
            nodes.forEach(function(n) { n.classList.remove('done', 'now'); });
            labels.forEach(function(lb, k) {
                timers.push(setTimeout(function() {
                    nodes.forEach(function(n, j) {
                        n.classList.toggle('done', j < k);
                        n.classList.toggle('now', j === k);
                    });
                    line.style.setProperty('--pos', (k / (nodes.length - 1) * 100) + '%');
                    say.textContent = lb;
                    if (k === 1) {
                        var left = Math.round(stock / CR),
                            want = Math.max(1, Math.round(q / CR));
                        crates.forEach(function(c, m) { if (m >= left - want && m < left) c.classList.add('fly'); });
                        stock -= q;
                        setTimeout(function() {
                            crates.forEach(function(c) {
                                if (c.classList.contains('fly')) {
                                    c.classList.remove('fly', 'sel');
                                    c.classList.add('gone');
                                }
                            });
                            render();
                        }, reduce ? 0 : 1000);
                    }
                    if (k === 3) road.classList.add('go');
                    if (k === labels.length - 1) timers.push(setTimeout(function() {
                        nodes[k].classList.remove('now');
                        nodes[k].classList.add('done');
                        busy = false;
                        say.textContent = 'Done! ' + q + ' kg was ordered and ' + stock + ' kg is still in stock. Nothing was saved. This was a simulation.';
                        go.disabled = false;
                        window.fcBurst();
                    }, reduce ? 0 : 900));
                }, k * d));
            });
        };
        var reset = function() {
            timers.forEach(clearTimeout);
            timers = [];
            stock = STOCK;
            busy = false;
            nodes.forEach(function(n) { n.classList.remove('done', 'now'); });
            line.style.setProperty('--pos', '0%');
            road.classList.remove('go');
            crates.forEach(function(c) { c.className = 'cr'; });
            render();
        };
        rg.addEventListener('input', render);
        go.addEventListener('click', play);
        rst.addEventListener('click', reset);
        $$('.os-ctl button', s).forEach(function(b) {
            b.addEventListener('click', function() {
                rg.value = Math.max(0, Math.min(600, (+rg.value) + (+b.getAttribute('data-d'))));
                render();
            });
        });
        render();
    }

    // ---------- System page live panel ----------
    var sys = $('[data-sys]');
    if (sys) {
        var url = sys.getAttribute('data-url'),
            EVERY = 10,
            left = EVERY,
            first = true;
        var setNum = function(el, to) {
            var pre = el.getAttribute('data-pre') || '',
                suf = el.getAttribute('data-suf') || '',
                from = parseFloat(el.getAttribute('data-cur') || '0');
            el.setAttribute('data-cur', to);
            if (reduce || from === to) { el.textContent = pre + n0(to) + suf; return; }
            var t0 = performance.now(),
                f = function(t) {
                    var k = Math.min(1, (t - t0) / 900);
                    el.textContent = pre + n0(from + (to - from) * (1 - Math.pow(1 - k, 3))) + suf;
                    if (k < 1) requestAnimationFrame(f);
                };
            requestAnimationFrame(f);
        };
        var svc = function(k, ok, ms) {
            var row = $('[data-svc=' + k + ']');
            if (!row) return;
            var card = row.parentNode;
            row.className = 'svc ' + (ok ? 'ok' : 'down');
            $('.svc-s', row).textContent = ok ? 'Online' : (k === 'redis' ? 'Offline (the app uses SQL instead)' : 'Offline');
            $('.lat i', card).style.width = ok ? Math.min(100, Math.max(6, ms / 2)) + '%' : '100%';
            $('.svc-m', card).textContent = ok ? 'Answered in ' + ms + ' ms' : 'No answer';
        };
        var apply = function(d) {
            $$('[data-h]').forEach(function(el) { var k = el.getAttribute('data-h'); if (d[k] !== undefined) setNum(el, +d[k]); });
            svc('db', d.dbOk, d.dbMs);
            svc('redis', d.redisOk, d.redisMs);
            var score = 100 - (d.dbOk ? 0 : 50) - (d.redisOk ? 0 : 15) - (d.outFail > 0 ? 20 : 0) - Math.min(15, d.pendLogi * 5);
            score = Math.max(0, score);
            $$('[data-gk=health]').forEach(function(g) { g.style.setProperty('--cv', score); var t = $('text', g); if (t) t.textContent = score + '%'; });
            var hl = $('#hlabel');
            if (hl) hl.textContent = score >= 90 ? 'Excellent' : score >= 70 ? 'Good' : 'Needs attention';
            var ul = $('#alerts');
            if (ul) {
                ul.innerHTML = '';
                var add = function(c, t) {
                    var li = document.createElement('li');
                    li.className = 'al ' + c;
                    var sp = document.createElement('span');
                    sp.textContent = t;
                    li.appendChild(sp);
                    ul.appendChild(li);
                };
                if (!d.dbOk) add('bad', '🗄️ The database is not answering');
                if (!d.redisOk) add('warn', '⚡ Redis is offline. Prices come from SQL.');
                if (d.outFail > 0) add('bad', '📨 ' + d.outFail + ' background event(s) failed');
                if (d.pendLogi > 0) add('warn', '🚚 ' + d.pendLogi + ' booking(s) need a partner');
                if (d.locked > 0) add('info', '🔒 ' + d.locked + ' locked account(s)');
                if (!ul.children.length) add('ok', '✅ Everything looks healthy');
            }
            var u = $('[data-upd]');
            if (u) u.textContent = 'Updated ' + new Date().toLocaleTimeString('en-IN');
            first = false;
        };
        var poll = function() { fetch(url, { credentials: 'same-origin', headers: { Accept: 'application/json' } }).then(function(r) { if (!r.ok) throw 0; return r.json(); }).then(apply).catch(function() { var u = $('[data-upd]'); if (u) u.textContent = 'Connection lost. Retrying…'; }); };
        var snap = $('#snap');
        if (snap) { try { apply(JSON.parse(snap.textContent)); } catch (e) { poll(); } } else poll();
        var clk = $('#clk'),
            bar = $('#cdbar');
        setInterval(function() {
            if (clk) clk.textContent = new Date().toLocaleTimeString('en-IN');
            if (document.hidden) return;
            left--;
            if (bar) bar.style.width = ((EVERY - left) / EVERY * 100) + '%';
            if (left <= 0) {
                left = EVERY;
                if (bar) bar.style.width = '0%';
                poll();
            }
        }, 1000);
        var rf = $('[data-refresh]');
        if (rf) rf.addEventListener('click', function() {
            left = EVERY;
            poll();
        });
    }
})();

/* ===== order storyboard + profile page ===== */
(function() {
    var $ = function(s, r) { return (r || document).querySelector(s); };
    var $$ = function(s, r) { return Array.prototype.slice.call((r || document).querySelectorAll(s)); };
    var reduce = matchMedia('(prefers-reduced-motion: reduce)').matches;

    // ---------- storyboard ----------
    var box = document.getElementById('story');
    if (box) {
        var O = { i: '🛒', w: '👩', t: 'Order', s: 'You order 100 kg of tomatoes.', c: 'g' };
        var T = { i: '⏱️', w: '👨‍🌾', t: 'Farmer decides', s: 'The farmer has 24 hours to answer.', c: 'g' };
        var back = { i: '🔁', w: '⚙️', t: 'Stock back', s: 'The 100 kg goes back on sale.', c: 'r' };
        var zero = { i: '😊', w: '👩', t: 'Pay nothing', s: 'You owe nothing. No transport was booked.', c: 'r' };
        var other = { i: '🛍️', w: '👩', t: 'Try another', s: 'Order from another farmer.', c: 'r' };
        var SC = {
            yes: {
                bad: false,
                end: [
                    ['🎉', 'Goods delivered'],
                    ['💵', 'Farmer paid directly']
                ],
                steps: [O, T,
                    { i: '👍', w: '👨‍🌾', t: 'Says YES', s: 'The farmer accepts your order.', c: 'g' },
                    { i: '🚚', w: '⚙️', t: 'Transport', s: 'A vehicle is arranged. Phone numbers are shared.', c: 'g' },
                    { i: '📦', w: '👨‍🌾', t: 'Handover', s: 'The farmer gives the goods to the driver.', c: 'g' },
                    { i: '🏠', w: '👩', t: 'You receive', s: 'The goods reach you. Press “I received”.', c: 'g' },
                    { i: '💵', w: '👩', t: 'You pay', s: 'Pay the farmer directly. Cash or UPI.', c: 'g' }
                ]
            },
            no: {
                bad: true,
                end: [
                    ['😊', 'Nothing to pay'],
                    ['🔁', 'Stock is back']
                ],
                steps: [O, T,
                    { i: '👎', w: '👨‍🌾', t: 'Says NO', s: 'The farmer declines and tells you why.', c: 'r' },
                    back, zero, other
                ]
            },
            none: {
                bad: true,
                end: [
                    ['😊', 'Nothing to pay'],
                    ['🔁', 'Stock is back']
                ],
                steps: [O,
                    { i: '⌛', w: '⚙️', t: '24 hours pass', s: 'We wait 24 hours for the farmer.', c: 'g' },
                    { i: '🔕', w: '👨‍🌾', t: 'No answer', s: 'The farmer did not reply.', c: 'r' },
                    back, zero, other
                ]
            }
        };
        var key = 'yes',
            idx = -1,
            timer = null,
            hold = false,
            wait = 0;
        var ol = $('.st-steps', box),
            inn = $('.st-in', box),
            line = $('.st-line', box),
            par = $('.st-parcel', box),
            say = $('.st-say', box),
            face = $('.st-face', box),
            sp = $('p', say),
            end = $('.st-end', box);

        var build = function() {
            var d = SC[key],
                n = d.steps.length;
            ol.innerHTML = '';
            inn.style.setProperty('--n', n);
            d.steps.forEach(function(s, i) {
                var li = document.createElement('li');
                li.className = s.c === 'r' ? 'r' : '';
                li.innerHTML = '<span class="st-ic">' + s.i + '<span class="st-w">' + s.w + '</span></span><b>' + s.t + '</b>';
                li.addEventListener('click', function() { show(i); });
                ol.appendChild(li);
            });
            line.classList.toggle('bad', d.bad);
            end.className = 'st-end' + (d.bad ? ' bad' : '');
            end.innerHTML = d.end.map(function(e) { return '<span><em>' + e[0] + '</em>' + e[1] + '</span>'; }).join('');
            idx = -1;
            par.style.setProperty('--px', 0);
            line.style.setProperty('--pp', '0%');
        };
        var show = function(i) {
            var d = SC[key],
                n = d.steps.length,
                s = d.steps[i];
            idx = i;
            $$('li', ol).forEach(function(li, k) { li.classList.toggle('done', k < i);
                li.classList.toggle('on', k === i); });
            par.style.setProperty('--px', ((i + 0.5) / n * 100).toFixed(2));
            line.style.setProperty('--pp', (i / (n - 1) * 100).toFixed(1) + '%');
            face.textContent = s.w;
            sp.textContent = s.s;
            say.classList.remove('swap');
            void say.offsetWidth;
            say.classList.add('swap');
            end.classList.toggle('show', i === n - 1);
        };
        var start = function() {
            clearInterval(timer);
            if (reduce) return;
            timer = setInterval(function() {
                if (hold || document.hidden) return;
                var n = SC[key].steps.length;
                if (idx >= n - 1) { if (++wait >= 2) { wait = 0;
                        end.classList.remove('show');
                        show(0); } return; }
                wait = 0;
                show(idx + 1);
            }, 2300);
        };
        var restart = function() { build(); if (reduce) { show(SC[key].steps.length - 1);
                $$('li', ol).forEach(function(li) { li.classList.add('done'); }); } else show(0);
            start(); };
        $$('[data-sc]', box).forEach(function(b) {
            b.addEventListener('click', function() {
                key = b.getAttribute('data-sc');
                $$('[data-sc]', box).forEach(function(x) { x.classList.toggle('on', x === b);
                    x.setAttribute('aria-pressed', String(x === b)); });
                restart();
            });
        });
        $('.st-replay', box).addEventListener('click', restart);
        box.addEventListener('mouseenter', function() { hold = true; });
        box.addEventListener('mouseleave', function() { hold = false; });
        new IntersectionObserver(function(es, o) { if (es[0].isIntersecting) { restart();
                o.disconnect(); } }, { threshold: 0.25 }).observe(box);
        build();
    }

    // ---------- profile ----------
    var f = document.getElementById('pfForm');
    if (f) {
        var ph = $('#Phone', f),
            pwb = document.getElementById('pwBox'),
            orig = f.getAttribute('data-orig') || '';
        var chk = function() { if (pwb) pwb.classList.toggle('show', (ph.value || '') !== orig || !!$('.fmsg:not(:empty)', pwb)); };
        ph.addEventListener('input', function() { var d = ph.value.replace(/\D/g, '').slice(0, 10); if (d !== ph.value) ph.value = d;
            chk(); });
        chk();
    }
    var pf = document.getElementById('pwForm');
    if (pf) {
        var npw = $('#npw'),
            rpw = $('#rpw'),
            mt = $('#npwMeter i'),
            hint = $('#npwHint'),
            lis = $$('#npwList li'),
            mh = $('#rpwHint');
        var rules = [function(v) { return v.length >= 8; }, function(v) { return /[a-z]/.test(v) && /[A-Z]/.test(v); }, function(v) { return /\d/.test(v); }, function(v) { return /[^A-Za-z0-9]/.test(v); }];
        var up = function() {
            var v = npw.value,
                s = 0;
            lis.forEach(function(li, k) { var ok = rules[k](v);
                li.classList.toggle('ok', ok); if (ok) s++; });
            mt.style.width = s * 25 + '%';
            mt.setAttribute('data-s', s);
            hint.textContent = ['Too weak', 'Weak', 'Okay', 'Good', 'Strong 💪'][s];
            if (rpw.value) { var m = v === rpw.value;
                mh.textContent = m ? '✓ Passwords match' : '✗ Passwords do not match';
                mh.className = m ? 'ok' : 'bad'; } else mh.textContent = '';
        };
        npw.addEventListener('input', up);
        rpw.addEventListener('input', up);
        up();
    }
    $$('.pf-g').forEach(function(g) { g.style.setProperty('--cv', g.getAttribute('data-v') || 0); });
})();