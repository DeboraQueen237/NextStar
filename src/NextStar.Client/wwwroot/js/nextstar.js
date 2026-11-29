window.nextstarUI = {
    getStorage: (key) => {
        try { return localStorage.getItem(key); } catch { return null; }
    },
    setStorage: (key, val) => {
        try { localStorage.setItem(key, val); } catch { }
    },
    setTheme: (theme) => {
        try { localStorage.setItem("nextstar_theme", theme); } catch { }
        let resolved = theme;
        if (theme === "system") {
            resolved = window.matchMedia && window.matchMedia("(prefers-color-scheme: dark)").matches ? "dark" : "light";
        }
        document.documentElement.setAttribute("data-theme", resolved);
    },
    setLanguage: (lang) => {
        try { localStorage.setItem("nextstar_lang", lang); } catch { }
        document.documentElement.lang = lang;
    },
    printPage: () => window.print(),
    downloadBase64: (fileName, contentType, base64) => {
        const bytes = atob(base64);
        const arr = new Uint8Array(bytes.length);
        for (let i = 0; i < bytes.length; i++) arr[i] = bytes.charCodeAt(i);
        const blob = new Blob([arr], { type: contentType });
        const url = URL.createObjectURL(blob);
        const a = document.createElement("a");
        a.href = url;
        a.download = fileName;
        document.body.appendChild(a);
        a.click();
        document.body.removeChild(a);
        setTimeout(() => URL.revokeObjectURL(url), 1000);
    },
    downloadText: (fileName, contentType, text) => {
        const blob = new Blob(["\uFEFF" + text], { type: contentType });
        const url = URL.createObjectURL(blob);
        const a = document.createElement("a");
        a.href = url;
        a.download = fileName;
        document.body.appendChild(a);
        a.click();
        document.body.removeChild(a);
        setTimeout(() => URL.revokeObjectURL(url), 1000);
    },
    startVoiceDictation: (lang, dotNetRef) => {
        const SR = window.SpeechRecognition || window.webkitSpeechRecognition;
        if (!SR) {
            dotNetRef.invokeMethodAsync("OnVoiceUnsupported");
            return;
        }
        const rec = new SR();
        rec.lang = lang === "en" ? "en-US" : "fr-FR";
        rec.interimResults = false;
        rec.maxAlternatives = 1;
        rec.onresult = (e) => {
            const text = e.results[0][0].transcript;
            dotNetRef.invokeMethodAsync("OnVoiceResult", text);
        };
        rec.onerror = () => dotNetRef.invokeMethodAsync("OnVoiceEnded");
        rec.onend = () => dotNetRef.invokeMethodAsync("OnVoiceEnded");
        rec.start();
    }
};

// Initialize saved theme immediately before Blazor boots to avoid flash
(function () {
    try {
        const saved = localStorage.getItem("nextstar_theme") || "dark";
        window.nextstarUI.setTheme(saved);
    } catch { }
})();

// =========================================================================
// NEXTSTAR ARENA 60 FPS CANVAS ENGINE (Live Simulation + Playable FIFA Mode)
// =========================================================================
window.nextstarArena = (function () {
    let rafId = null;
    let canvas = null;
    let ctx = null;
    let mode = "sim"; // "sim" or "play"
    let dotNetRef = null;
    let paused = false;
    let speed = 1;
    let matchSeconds = 0; // 0..90 for sim, 0..120 real seconds for playable 2-min match
    let homeScore = 0;
    let awayScore = 0;
    let goalBanner = { text: "", timer: 0, color: "#E5B95C" };
    let particles = [];
    let keys = {};
    let joy = { dx: 0, dy: 0 };
    let controlledIdx = 9;
    let ball = { x: 450, y: 270, vx: 0, vy: 0, owner: null, trail: [] };
    let homePlayers = [];
    let awayPlayers = [];
    let simEvents = [];
    let nextEventIdx = 0;
    let tactics = { pressing: 60, blockHeight: 55, tempo: 60 };
    let lastTs = 0;
    let hudTick = 0;

    const W = 900;
    const H = 540;

    function makeTeamPlayers(roster, isHome) {
        const defaultPos = [
            [0.07, 0.50], [0.22, 0.16], [0.20, 0.39], [0.20, 0.61], [0.22, 0.84],
            [0.37, 0.50], [0.46, 0.28], [0.46, 0.72], [0.66, 0.18], [0.70, 0.50], [0.66, 0.82]
        ];
        return defaultPos.map((pos, i) => {
            const src = roster && roster[i] ? roster[i] : null;
            const bx = isHome ? pos[0] * W : (1 - pos[0]) * W;
            const by = pos[1] * H;
            return {
                idx: i,
                isHome,
                isGk: i === 0,
                name: src ? src.name : (isHome ? `NS ${i + 1}` : `Opp ${i + 1}`),
                num: src ? src.shirtNumber : (i + 1),
                x: bx, y: by, baseX: bx, baseY: by, vx: 0, vy: 0,
                speed: src ? (src.speed || 76) : 74,
                passing: src ? (src.passing || 76) : 73,
                shooting: src ? (src.shooting || 75) : 73,
                dribbling: src ? (src.dribbling || 76) : 72,
                endurance: src ? (src.endurance || 78) : 75,
                tactics: src ? (src.tactics || 75) : 74,
                stamina: 100,
                skin: src ? src.skinTone : (i % 2 === 0 ? "#D59B6E" : "#7B4628"),
                hair: src ? src.hairColor : "#141214",
                kit1: isHome ? (src ? src.jerseyPrimary : "#0B1F3A") : "#991B1B",
                kit2: isHome ? (src ? src.jerseySecondary : "#1B7F9E") : "#FDE047"
            };
        });
    }

    function drawPitch() {
        // Mowed stadium grass stripes
        const stripes = 12;
        const sw = W / stripes;
        for (let i = 0; i < stripes; i++) {
            ctx.fillStyle = i % 2 === 0 ? "#11694b" : "#147855";
            ctx.fillRect(i * sw, 0, sw + 1, H);
        }
        // Subtle radial floodlight glow
        const grad = ctx.createRadialGradient(W / 2, H / 2, 80, W / 2, H / 2, 520);
        grad.addColorStop(0, "rgba(255,255,255,0.06)");
        grad.addColorStop(1, "rgba(4,16,28,0.38)");
        ctx.fillStyle = grad;
        ctx.fillRect(0, 0, W, H);

        // Crisp white pitch lines
        ctx.strokeStyle = "rgba(255,255,255,0.68)";
        ctx.lineWidth = 2;
        ctx.strokeRect(24, 20, W - 48, H - 40);
        // Halfway line & center circle
        ctx.beginPath();
        ctx.moveTo(W / 2, 20);
        ctx.lineTo(W / 2, H - 20);
        ctx.stroke();
        ctx.beginPath();
        ctx.arc(W / 2, H / 2, 66, 0, Math.PI * 2);
        ctx.stroke();
        ctx.fillStyle = "#fff";
        ctx.beginPath();
        ctx.arc(W / 2, H / 2, 4, 0, Math.PI * 2);
        ctx.fill();

        // Penalty boxes & goals
        ctx.strokeRect(24, H / 2 - 120, 118, 240);
        ctx.strokeRect(24, H / 2 - 56, 44, 112);
        ctx.strokeRect(W - 142, H / 2 - 120, 118, 240);
        ctx.strokeRect(W - 68, H / 2 - 56, 44, 112);

        // Goal nets
        ctx.fillStyle = "rgba(255,255,255,0.16)";
        ctx.fillRect(8, H / 2 - 46, 16, 92);
        ctx.strokeRect(8, H / 2 - 46, 16, 92);
        ctx.fillRect(W - 24, H / 2 - 46, 16, 92);
        ctx.strokeRect(W - 24, H / 2 - 46, 16, 92);

        // Center watermark star
        ctx.save();
        ctx.globalAlpha = 0.08;
        ctx.fillStyle = "#E5B95C";
        ctx.font = "700 22px 'Space Grotesk', sans-serif";
        ctx.textAlign = "center";
        ctx.fillText("NEXTSTAR ARENA", W / 2, H / 2 + 92);
        ctx.restore();
    }

    function drawPlayerAvatar(p, isControlled) {
        ctx.save();
        // Ground shadow
        ctx.fillStyle = "rgba(0,0,0,0.32)";
        ctx.beginPath();
        ctx.ellipse(p.x, p.y + 13, 14, 6, 0, 0, Math.PI * 2);
        ctx.fill();

        // Controlled gold FIFA indicator ring
        if (isControlled) {
            ctx.strokeStyle = "#E5B95C";
            ctx.lineWidth = 3;
            ctx.beginPath();
            ctx.arc(p.x, p.y, 19, 0, Math.PI * 2);
            ctx.stroke();
            // Triangle marker above head
            ctx.fillStyle = "#E5B95C";
            ctx.beginPath();
            ctx.moveTo(p.x, p.y - 22);
            ctx.lineTo(p.x - 6, p.y - 31);
            ctx.lineTo(p.x + 6, p.y - 31);
            ctx.closePath();
            ctx.fill();
        }

        // Jersey shoulders/torso (FIFA-style stylized top-down athlete)
        ctx.fillStyle = p.isGk ? (p.isHome ? "#E5B95C" : "#0EA5E9") : p.kit1;
        ctx.beginPath();
        ctx.ellipse(p.x, p.y + 3, 13, 10, 0, 0, Math.PI * 2);
        ctx.fill();
        // Jersey accent stripe
        ctx.strokeStyle = p.kit2;
        ctx.lineWidth = 3;
        ctx.beginPath();
        ctx.moveTo(p.x - 8, p.y + 3);
        ctx.lineTo(p.x + 8, p.y + 3);
        ctx.stroke();

        // Head (skin tone + hair cap)
        ctx.fillStyle = p.skin;
        ctx.beginPath();
        ctx.arc(p.x, p.y - 4, 7.5, 0, Math.PI * 2);
        ctx.fill();
        ctx.fillStyle = p.hair;
        ctx.beginPath();
        ctx.arc(p.x, p.y - 6.5, 6.8, Math.PI, Math.PI * 2);
        ctx.fill();

        // Shirt number badge
        ctx.fillStyle = "#ffffff";
        ctx.font = "700 9px 'Space Grotesk', sans-serif";
        ctx.textAlign = "center";
        ctx.fillText(String(p.num), p.x, p.y + 8);

        // Stamina micro-bar + name tag for controlled or ball holder
        if (isControlled || ball.owner === p) {
            const bw = 28;
            ctx.fillStyle = "rgba(11,31,58,0.85)";
            ctx.fillRect(p.x - bw / 2, p.y + 18, bw, 4);
            ctx.fillStyle = p.stamina > 50 ? "#22C55E" : p.stamina > 25 ? "#E5B95C" : "#EF4444";
            ctx.fillRect(p.x - bw / 2, p.y + 18, bw * (p.stamina / 100), 4);
            ctx.fillStyle = "rgba(255,255,255,0.92)";
            ctx.font = "600 9px 'DM Sans', sans-serif";
            ctx.fillText(p.name.split(" ")[0], p.x, p.y + 31);
        }
        ctx.restore();
    }

    function drawBall() {
        // Motion trail
        for (let i = 0; i < ball.trail.length; i++) {
            const pt = ball.trail[i];
            ctx.fillStyle = `rgba(229,185,92,${(i + 1) / (ball.trail.length * 3)})`;
            ctx.beginPath();
            ctx.arc(pt.x, pt.y, 4.5, 0, Math.PI * 2);
            ctx.fill();
        }
        // Shadow
        ctx.fillStyle = "rgba(0,0,0,0.35)";
        ctx.beginPath();
        ctx.ellipse(ball.x + 2, ball.y + 5, 6, 3, 0, 0, Math.PI * 2);
        ctx.fill();
        // Football sphere
        ctx.fillStyle = "#ffffff";
        ctx.beginPath();
        ctx.arc(ball.x, ball.y, 6, 0, Math.PI * 2);
        ctx.fill();
        ctx.strokeStyle = "#0B1F3A";
        ctx.lineWidth = 1.5;
        ctx.stroke();
        ctx.fillStyle = "#0B1F3A";
        ctx.beginPath();
        ctx.arc(ball.x, ball.y, 2.2, 0, Math.PI * 2);
        ctx.fill();
    }

    function spawnSparks(x, y, color, count) {
        for (let i = 0; i < count; i++) {
            const a = Math.random() * Math.PI * 2;
            const s = 1.5 + Math.random() * 4;
            particles.push({ x, y, vx: Math.cos(a) * s, vy: Math.sin(a) * s, life: 1, color });
        }
    }

    function resetKickoff() {
        ball.x = W / 2; ball.y = H / 2; ball.vx = 0; ball.vy = 0; ball.owner = null; ball.trail = [];
        homePlayers.forEach(p => { p.x = p.baseX; p.y = p.baseY; });
        awayPlayers.forEach(p => { p.x = p.baseX; p.y = p.baseY; });
    }

    function updateSim(dt) {
        if (paused) return;
        matchSeconds = Math.min(90, matchSeconds + dt * 2.4 * speed);

        // Trigger scheduled deterministic events
        while (nextEventIdx < simEvents.length && simEvents[nextEventIdx].minute <= matchSeconds) {
            const ev = simEvents[nextEventIdx++];
            const tx = Math.max(40, Math.min(W - 40, (ev.pitchX / 100) * W));
            const ty = Math.max(40, Math.min(H - 40, (ev.pitchY / 100) * H));
            ball.vx = (tx - ball.x) * 2.5;
            ball.vy = (ty - ball.y) * 2.5;
            if (ev.type === "But") {
                const isHomeGoal = ev.pitchX > 50;
                if (isHomeGoal) homeScore++; else awayScore++;
                goalBanner = { text: `⚽ BUT ! ${ev.team} (${ev.minute}')`, timer: 2.2, color: isHomeGoal ? "#E5B95C" : "#F87171" };
                spawnSparks(tx, ty, goalBanner.color, 28);
            }
            if (dotNetRef) dotNetRef.invokeMethodAsync("OnSimEventTriggered", Math.floor(matchSeconds), homeScore, awayScore, nextEventIdx);
        }

        // Smooth organic ball & player flow
        ball.x += ball.vx * dt;
        ball.y += ball.vy * dt;
        ball.vx *= 0.94;
        ball.vy *= 0.94;
        if (Math.hypot(ball.vx, ball.vy) < 12) {
            const angle = matchSeconds * 0.8;
            ball.vx += Math.cos(angle) * 45;
            ball.vy += Math.sin(angle * 1.3) * 35;
        }
        ball.x = Math.max(36, Math.min(W - 36, ball.x));
        ball.y = Math.max(32, Math.min(H - 32, ball.y));

        const blockShift = (tactics.blockHeight - 50) * 1.4;
        const pressPull = tactics.pressing / 220;

        homePlayers.forEach((p, idx) => {
            const targetX = p.isGk ? p.baseX : Math.max(60, Math.min(W - 60, p.baseX + blockShift + (ball.x - W / 2) * (0.28 + pressPull)));
            const targetY = p.isGk ? Math.max(H / 2 - 50, Math.min(H / 2 + 50, ball.y)) : Math.max(40, Math.min(H - 40, p.baseY + (ball.y - H / 2) * 0.35 + Math.sin(matchSeconds + idx) * 14));
            p.x += (targetX - p.x) * Math.min(1, dt * 2.8);
            p.y += (targetY - p.y) * Math.min(1, dt * 2.8);
            p.stamina = Math.max(35, 100 - matchSeconds * (0.45 + tactics.pressing * 0.003));
        });

        awayPlayers.forEach((p, idx) => {
            const targetX = p.isGk ? p.baseX : Math.max(60, Math.min(W - 60, p.baseX + (ball.x - W / 2) * 0.42));
            const targetY = p.isGk ? Math.max(H / 2 - 50, Math.min(H / 2 + 50, ball.y)) : Math.max(40, Math.min(H - 40, p.baseY + (ball.y - H / 2) * 0.35 + Math.cos(matchSeconds + idx) * 14));
            p.x += (targetX - p.x) * Math.min(1, dt * 2.6);
            p.y += (targetY - p.y) * Math.min(1, dt * 2.6);
        });

        if (matchSeconds >= 90 && !paused) {
            paused = true;
            if (dotNetRef) dotNetRef.invokeMethodAsync("OnSimFinished", homeScore, awayScore);
        }
    }

    function updatePlayable(dt) {
        if (paused) return;
        matchSeconds += dt;
        const matchMin = Math.min(90, Math.floor((matchSeconds / 90) * 90));

        // Player movement (WASD / ZQSD / Arrows / Touch Joystick)
        const ctrl = homePlayers[controlledIdx];
        let mx = joy.dx;
        let my = joy.dy;
        if (keys["ArrowUp"] || keys["KeyW"] || keys["KeyZ"]) my -= 1;
        if (keys["ArrowDown"] || keys["KeyS"]) my += 1;
        if (keys["ArrowLeft"] || keys["KeyA"] || keys["KeyQ"]) mx -= 1;
        if (keys["ArrowRight"] || keys["KeyD"]) mx += 1;

        const len = Math.hypot(mx, my);
        const sprinting = (keys["ShiftLeft"] || keys["ShiftRight"]) && ctrl.stamina > 8;
        const maxSpd = (125 + ctrl.speed * 1.45) * (sprinting ? 1.32 : 1.0) * (ctrl.stamina < 25 ? 0.78 : 1.0);
        if (len > 0.05) {
            ctrl.vx = (mx / len) * maxSpd;
            ctrl.vy = (my / len) * maxSpd;
            ctrl.x = Math.max(30, Math.min(W - 30, ctrl.x + ctrl.vx * dt));
            ctrl.y = Math.max(26, Math.min(H - 26, ctrl.y + ctrl.vy * dt));
            if (sprinting) ctrl.stamina = Math.max(0, ctrl.stamina - dt * (24 - ctrl.endurance * 0.14));
        } else {
            ctrl.vx *= 0.8; ctrl.vy *= 0.8;
            ctrl.stamina = Math.min(100, ctrl.stamina + dt * 9);
        }

        // Teammate AI
        homePlayers.forEach((p, idx) => {
            if (idx === controlledIdx) return;
            const tx = p.isGk ? p.baseX : Math.max(55, Math.min(W - 65, p.baseX + (ball.x - W / 2) * 0.45));
            const ty = p.isGk ? Math.max(H / 2 - 48, Math.min(H / 2 + 48, ball.y)) : Math.max(38, Math.min(H - 38, p.baseY + (ball.y - H / 2) * 0.35));
            const dx = tx - p.x, dy = ty - p.y, dist = Math.hypot(dx, dy);
            if (dist > 4) {
                const sp = 85 + p.tactics * 0.9;
                p.x += (dx / dist) * Math.min(dist, sp * dt);
                p.y += (dy / dist) * Math.min(dist, sp * dt);
            }
        });

        // Opponent AI (press ball carrier, pass & shoot)
        let chaser = awayPlayers[1];
        let minD = 9999;
        awayPlayers.forEach((p, idx) => {
            if (idx === 0) return;
            const d = Math.hypot(ball.x - p.x, ball.y - p.y);
            if (d < minD) { minD = d; chaser = p; }
        });

        awayPlayers.forEach((p) => {
            let tx, ty;
            if (ball.owner === p) {
                // Dribble toward home goal (left)
                tx = 50; ty = H / 2 + Math.sin(matchSeconds * 2) * 40;
                if (p.x < 210 && Math.random() < dt * 2.2) {
                    const spread = (100 - p.shooting) * 0.65;
                    const aimY = H / 2 + (Math.random() - 0.5) * (60 + spread);
                    const ang = Math.atan2(aimY - p.y, 16 - p.x);
                    ball.owner = null;
                    ball.vx = Math.cos(ang) * 430;
                    ball.vy = Math.sin(ang) * 430;
                    spawnSparks(p.x, p.y, "#F87171", 8);
                }
            } else if (p === chaser) {
                tx = ball.x; ty = ball.y;
            } else {
                tx = p.isGk ? p.baseX : Math.max(60, Math.min(W - 60, p.baseX + (ball.x - W / 2) * 0.42));
                ty = p.isGk ? Math.max(H / 2 - 48, Math.min(H / 2 + 48, ball.y)) : Math.max(38, Math.min(H - 38, p.baseY + (ball.y - H / 2) * 0.35));
            }
            const dx = tx - p.x, dy = ty - p.y, dist = Math.hypot(dx, dy);
            if (dist > 3) {
                const sp = (p === chaser ? 128 : 95) + p.speed * 0.72;
                p.x += (dx / dist) * Math.min(dist, sp * dt);
                p.y += (dy / dist) * Math.min(dist, sp * dt);
            }
        });

        // Ball ownership & physics
        if (ball.owner) {
            const o = ball.owner;
            const ang = Math.hypot(o.vx, o.vy) > 5 ? Math.atan2(o.vy, o.vx) : (o.isHome ? 0 : Math.PI);
            ball.x = o.x + Math.cos(ang) * 14;
            ball.y = o.y + Math.sin(ang) * 14;
            ball.vx = o.vx; ball.vy = o.vy;
            // Steal check
            const opps = o.isHome ? awayPlayers : homePlayers;
            for (const opp of opps) {
                if (Math.hypot(opp.x - o.x, opp.y - o.y) < 17) {
                    const keepChance = o.dribbling / 100;
                    if (Math.random() > keepChance * 0.92) {
                        ball.owner = opp;
                        if (opp.isHome) controlledIdx = opp.idx;
                        break;
                    }
                }
            }
        } else {
            ball.x += ball.vx * dt;
            ball.y += ball.vy * dt;
            ball.vx *= 0.975;
            ball.vy *= 0.975;

            // Bounce off touchlines except goals
            if (ball.y < 24 || ball.y > H - 24) { ball.vy *= -0.75; ball.y = Math.max(24, Math.min(H - 24, ball.y)); }
            const inGoalY = ball.y > H / 2 - 46 && ball.y < H / 2 + 46;
            if (!inGoalY && (ball.x < 26 || ball.x > W - 26)) { ball.vx *= -0.75; ball.x = Math.max(26, Math.min(W - 26, ball.x)); }

            // Goal detection!
            if (inGoalY && ball.x > W - 22) {
                homeScore++;
                goalBanner = { text: "⚽ BUT NEXTSTAR XI !", timer: 2.0, color: "#E5B95C" };
                spawnSparks(W - 24, ball.y, "#E5B95C", 32);
                resetKickoff();
            } else if (inGoalY && ball.x < 22) {
                awayScore++;
                goalBanner = { text: "⚽ BUT ADVERSAIRE !", timer: 2.0, color: "#F87171" };
                spawnSparks(24, ball.y, "#F87171", 32);
                resetKickoff();
            }

            // Pickup free ball
            const all = [...homePlayers, ...awayPlayers];
            for (const p of all) {
                if (Math.hypot(p.x - ball.x, p.y - ball.y) < 16) {
                    ball.owner = p;
                    if (p.isHome) controlledIdx = p.idx;
                    break;
                }
            }
        }

        if (matchSeconds >= 90) {
            paused = true;
            if (dotNetRef) dotNetRef.invokeMethodAsync("OnPlayMatchFinished", homeScore, awayScore);
        } else {
            hudTick += dt;
            if (hudTick > 0.35 && dotNetRef) {
                hudTick = 0;
                dotNetRef.invokeMethodAsync("OnHudUpdate", matchMin, homeScore, awayScore, Math.round(ctrl.stamina), ctrl.name);
            }
        }
    }

    function triggerAction(action) {
        if (mode !== "play" || paused) return;
        const ctrl = homePlayers[controlledIdx];
        if (action === "switch") {
            let best = controlledIdx, bestD = 9999;
            homePlayers.forEach((p, idx) => {
                if (idx === controlledIdx) return;
                const d = Math.hypot(p.x - ball.x, p.y - ball.y);
                if (d < bestD) { bestD = d; best = idx; }
            });
            controlledIdx = best;
            return;
        }
        if (action === "tackle") {
            if (ball.owner && !ball.owner.isHome && Math.hypot(ctrl.x - ball.owner.x, ctrl.y - ball.owner.y) < 42) {
                ball.owner = ctrl;
                spawnSparks(ctrl.x, ctrl.y, "#2DD4BF", 10);
            }
            return;
        }
        if (ball.owner !== ctrl) return;

        if (action === "pass" || action === "through") {
            // Find best forward teammate
            let target = homePlayers.filter(p => p !== ctrl).sort((a, b) => {
                const scoreA = (a.x - ctrl.x) * (action === "through" ? 1.8 : 1.0) - Math.hypot(a.x - ctrl.x, a.y - ctrl.y) * 0.45;
                const scoreB = (b.x - ctrl.x) * (action === "through" ? 1.8 : 1.0) - Math.hypot(b.x - ctrl.x, b.y - ctrl.y) * 0.45;
                return scoreB - scoreA;
            })[0];
            if (target) {
                const errRad = ((100 - ctrl.passing) / 100) * 0.18 * (Math.random() - 0.5);
                const lead = action === "through" ? 55 : 15;
                const ang = Math.atan2(target.y - ctrl.y, (target.x + lead) - ctrl.x) + errRad;
                const pwr = action === "through" ? 420 : 340;
                ball.owner = null;
                ball.vx = Math.cos(ang) * pwr;
                ball.vy = Math.sin(ang) * pwr;
                controlledIdx = target.idx;
                spawnSparks(ctrl.x, ctrl.y, "#2DD4BF", 6);
            }
        } else if (action === "shoot") {
            const disp = (100 - ctrl.shooting) * 0.75;
            const aimY = H / 2 + (Math.random() - 0.5) * (54 + disp);
            const ang = Math.atan2(aimY - ctrl.y, (W - 14) - ctrl.x);
            ball.owner = null;
            ball.vx = Math.cos(ang) * 540;
            ball.vy = Math.sin(ang) * 540;
            spawnSparks(ctrl.x, ctrl.y, "#E5B95C", 14);
        }
    }

    function loop(ts) {
        if (!canvas || !ctx) return;
        const dt = Math.min(0.05, (ts - (lastTs || ts)) / 1000);
        lastTs = ts;

        if (mode === "sim") updateSim(dt);
        else updatePlayable(dt);

        // Trail & particles
        ball.trail.push({ x: ball.x, y: ball.y });
        if (ball.trail.length > 10) ball.trail.shift();
        particles.forEach(pt => { pt.x += pt.vx; pt.y += pt.vy; pt.life -= dt * 1.8; });
        particles = particles.filter(pt => pt.life > 0);

        // Render
        ctx.clearRect(0, 0, W, H);
        drawPitch();
        homePlayers.forEach((p, i) => drawPlayerAvatar(p, mode === "play" && i === controlledIdx));
        awayPlayers.forEach(p => drawPlayerAvatar(p, false));
        drawBall();

        particles.forEach(pt => {
            ctx.fillStyle = pt.color;
            ctx.globalAlpha = Math.max(0, pt.life);
            ctx.beginPath();
            ctx.arc(pt.x, pt.y, 3.2, 0, Math.PI * 2);
            ctx.fill();
            ctx.globalAlpha = 1;
        });

        if (goalBanner.timer > 0) {
            goalBanner.timer -= dt;
            ctx.save();
            ctx.fillStyle = "rgba(11,31,58,0.88)";
            ctx.fillRect(W / 2 - 200, H / 2 - 42, 400, 84);
            ctx.strokeStyle = goalBanner.color;
            ctx.lineWidth = 3;
            ctx.strokeRect(W / 2 - 200, H / 2 - 42, 400, 84);
            ctx.fillStyle = goalBanner.color;
            ctx.font = "700 24px 'Space Grotesk', sans-serif";
            ctx.textAlign = "center";
            ctx.fillText(goalBanner.text, W / 2, H / 2 + 8);
            ctx.restore();
        }

        rafId = requestAnimationFrame(loop);
    }

    function onKeyDown(e) {
        if (mode !== "play") return;
        if (["Space", "ArrowUp", "ArrowDown", "ArrowLeft", "ArrowRight"].includes(e.code)) e.preventDefault();
        keys[e.code] = true;
        if (e.code === "Space") triggerAction("pass");
        if (e.code === "KeyX") triggerAction("shoot");
        if (e.code === "KeyC") triggerAction("through");
        if (e.code === "KeyE") triggerAction("tackle");
        if (e.code === "Tab" || e.code === "KeyR") { e.preventDefault(); triggerAction("switch"); }
    }
    function onKeyUp(e) { keys[e.code] = false; }

    return {
        start: (canvasId, runMode, homeRoster, awayRoster, events, ref) => {
            if (rafId) cancelAnimationFrame(rafId);
            canvas = document.getElementById(canvasId);
            if (!canvas) return;
            ctx = canvas.getContext("2d");
            mode = runMode;
            dotNetRef = ref;
            paused = false;
            matchSeconds = 0;
            homeScore = 0;
            awayScore = 0;
            nextEventIdx = 0;
            simEvents = events || [];
            homePlayers = makeTeamPlayers(homeRoster, true);
            awayPlayers = makeTeamPlayers(awayRoster, false);
            controlledIdx = 9;
            resetKickoff();
            if (mode === "play") ball.owner = homePlayers[9];
            window.removeEventListener("keydown", onKeyDown);
            window.removeEventListener("keyup", onKeyUp);
            window.addEventListener("keydown", onKeyDown);
            window.addEventListener("keyup", onKeyUp);
            lastTs = 0;
            rafId = requestAnimationFrame(loop);
        },
        setSpeed: (s) => { speed = s; },
        setPaused: (p) => { paused = p; },
        setTactics: (pressing, blockHeight, tempo) => { tactics = { pressing, blockHeight, tempo }; },
        setJoystick: (dx, dy) => { joy = { dx, dy }; },
        action: (act) => triggerAction(act),
        stop: () => {
            if (rafId) cancelAnimationFrame(rafId);
            rafId = null;
            window.removeEventListener("keydown", onKeyDown);
            window.removeEventListener("keyup", onKeyUp);
        }
    };
})();
