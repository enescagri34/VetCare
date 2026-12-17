(() => {
    "use strict";
    const byId = id => document.getElementById("vc-" + id);
    const panel = byId("panel"), launch = byId("launch"), log = byId("log"), auth = byId("auth");
    const bottom = byId("bottom"), send = byId("send"), reset = byId("reset"), state = byId("state");
    const question = send.querySelector("input");
    const csrf = auth.querySelector("[name=__RequestVerificationToken]").value;
    const money = n => n.toLocaleString("tr-TR", { style: "currency", currency: "TRY" });
    const day = iso => iso.slice(0, 10).split("-").reverse().join(".");
    const time = iso => iso.slice(11, 16);
    let catalog, busy = false, active, generation = 0;

    function node(parent, tag, text, className) {
        const el = document.createElement(tag);
        if (className) el.className = className;
        if (text != null) el.textContent = text;
        parent.append(el);
        return el;
    }
    function bubble(text, type = "") { node(log, "div", text, "vc-bubble " + type); }
    function card(title) {
        const el = node(log, "div", null, "vc-card");
        node(el, "strong", title);
        return el;
    }
    function row(parent, label, value) {
        const line = node(parent, "div", null, "vc-row");
        node(line, "span", label);
        node(line, "b", value);
    }
    function button(parent, title, action, style) {
        const b = node(parent, "button", title, style);
        b.type = "button";
        b.addEventListener("click", action);
        return b;
    }
    function retire() {
        if (active) active.querySelectorAll("input,select,button").forEach(el => el.disabled = true);
        active = null;
    }
    function bottomScroll() { log.scrollTop = log.scrollHeight; }
    function mode(provider) {
        byId("mode").textContent = provider ? "Gemini · AI Modu" : "MCP Demo Modu";
        send.hidden = !provider;
        byId("notice").textContent = provider
            ? "Gemini’ye yalnızca filtrelenmiş istek iletilir. Kişisel bilgi yazmayın."
            : "Hazır seçenekler gerçek MCP araçlarını çalıştırır.";
    }
    function welcome() {
        bubble("Merhaba! Bugün nasıl yardımcı olabilirim?");
        const intro = card("Aşılar ve randevular");
        node(intro, "p", "Geçmiş aşıları ve kayıtlı sonraki dozları görebilirsiniz. Randevu için önce uygun saatleri bulun.");
        node(intro, "small", "Her işlemde araç adına dokunarak MCP çağrısını inceleyebilirsiniz.");
        if (catalog.provider) node(intro, "p", "Örnek soru · Hayvanımın bir sonraki aşısı ne zaman?");
    }
    function connection(ready) {
        state.classList.toggle("ready", ready);
        state.textContent = ready ? "MCP bağlı · 3 araç" : "MCP bağlantısı yok";
    }
    function prompt(task, preset = {}) {
        retire();
        if (!catalog.pets.length) {
            bubble("Önce Hayvanlarım sayfasından bir hayvan ekleyin.");
            return;
        }
        const vaccines = task === "vaccines";
        const el = active = card(vaccines ? "Aşı takvimi" : task === "book" ? "Yeni randevu" : "Uygun saatleri bul");
        function field(title, tag) {
            const label = node(el, "label", title);
            const input = node(el, tag);
            input.id = "vc-field-" + log.children.length + "-" + el.children.length;
            label.htmlFor = input.id;
            return input;
        }
        function options(select, list, id) {
            select.replaceChildren();
            node(select, "option", "Seçin").value = "";
            list.forEach(v => node(select, "option", v.name).value = v.id);
            select.value = id ?? (list.length === 1 ? list[0].id : "");
        }
        const pet = field("Hayvanım", "select");
        options(pet, catalog.pets, preset.petId);
        let service, vet, date;
        if (!vaccines) {
            service = field("Hizmet", "select");
            options(service, catalog.services, preset.serviceId);
            vet = field("Veteriner hekim", "select");
            date = field("Randevu tarihi", "input");
            date.type = "date";
            date.min = catalog.today;
            date.max = catalog.lastDay;
            if (preset.date >= date.min && preset.date <= date.max) date.value = preset.date;
            const reload = async () => {
                const id = Number(service.value);
                options(vet, []);
                vet.disabled = true;
                if (!id) return;
                const res = await request({ action: "vets", serviceId: id });
                if (!res || el !== active || id !== Number(service.value)) return;
                options(vet, res.vets, preset.veterinarianId);
                vet.disabled = false;
                if (!res.vets.length) bubble("Bu hizmet için aktif hekim bulunamadı.");
                bottomScroll();
            };
            service.onchange = reload;
            if (preset.vets?.length) options(vet, preset.vets, preset.veterinarianId);
            else if (service.value) setTimeout(reload, 0);
            else options(vet, []);
        }
        const warning = node(el, "small");
        button(el, vaccines ? "Takvimi göster" : "Saatleri sorgula", () => {
            if (busy) return;
            if (!pet.value || (!vaccines && (!service.value || !vet.value || !date.value || !date.checkValidity()))) {
                warning.textContent = "Lütfen seçimleri tamamlayın ve geçerli bir gün belirleyin.";
                return;
            }
            const input = { action: vaccines ? "vaccines" : "slots", petId: +pet.value };
            if (!vaccines) Object.assign(input, { serviceId: +service.value, veterinarianId: +vet.value, date: date.value });
            run(input, pet.selectedOptions[0].text + (vaccines ? " · Aşı takvimi" : " · " + service.selectedOptions[0].text + " · " + day(date.value)));
        }, "vc-primary");
        bottomScroll();
    }
    function details(trace) {
        const box = node(log, "details");
        const summary = node(box, "summary", "MCP · " + (trace.success ? "Başarılı" : "Başarısız") + " · " + trace.elapsedMs + " ms");
        node(summary, "code", trace.tool);
        const output = { ...trace.result };
        delete output.petName;
        delete output.veterinarianName;
        delete output.species;
        node(box, "pre", JSON.stringify({ parameters: trace.parameters, result: trace.result ? output : null }, null, 2));
        box.addEventListener("toggle", () => {
            if (box.open) box.scrollIntoView({ block: "nearest" });
        });
    }
    function display(res) {
        if (res.demo) mode(null);
        if (res.disconnected) connection(false);
        if (res.error) bubble(res.error, "vc-error");
        if (res.message) bubble(res.message);
        if (res.prompt) prompt(res.prompt, res);
        const t = res.trace;
        if (t) {
            const data = t.result;
            if (t.success && t.tool === "get_pet_vaccination_schedule") {
                const el = card(data.petName + " · Aşı takvimi");
                if (!data.vaccinationHistory.length) node(el, "small", "Kayıt bulunmuyor.");
                const next = data.upcomingVaccinations[0];
                if (next) row(el, "Sıradaki doz", next.vaccineName + " · " + day(next.nextDoseDate));
                for (const item of data.vaccinationHistory) {
                    row(el, item.vaccineName, day(item.vaccinationDate));
                    node(el, "small", item.nextDoseDate ? "Sonraki doz · " + day(item.nextDoseDate) + " · " + item.status : "Sonraki doz belirtilmedi.");
                }
            } else if (t.success && t.tool === "get_available_appointment_slots" && data.availableSlots.length) {
                const el = active = card(data.serviceName + " · " + money(data.price));
                node(el, "small", data.veterinarianName + " · " + day(data.date) + " · " + data.durationMinutes + " dk");
                const list = node(el, "div", null, "vc-times");
                data.availableSlots.forEach(s => button(list, time(s.startTime), () => run({
                    action: "select", petId: res.petId, serviceId: data.serviceId,
                    veterinarianId: data.veterinarianId, startTime: s.startTime
                }, time(s.startTime) + " saatini seçtim.")));
            } else if (t.success && t.tool === "create_appointment") {
                const el = card("Randevu #" + data.appointmentId + " · Onay bekliyor");
                row(el, day(data.startTime), time(data.startTime) + " – " + time(data.endTime));
                node(el, "a", "Randevu detayını aç →").href = "/Appointments/Details/" + data.appointmentId;
            }
            details(t);
        }
        if (res.summary) {
            const s = res.summary, el = active = card("Randevunuzu onaylayın");
            row(el, "Hayvan", s.pet);
            row(el, "Hizmet", s.service);
            row(el, "Veteriner hekim", s.vet);
            row(el, "Tarih ve saat", day(s.startTime) + " · " + time(s.startTime));
            row(el, "Süre ve ücret", s.durationMinutes + " dk · " + money(s.price));
            node(el, "small", "Henüz kayıt oluşturulmadı. Onay 2 dakika geçerli.");
            button(el, "Onayla ve randevu oluştur", () => run({ action: "confirm", confirmation: res.confirmation }, "Randevuyu onaylıyorum."), "vc-primary");
            button(el, "Vazgeç", () => run({ action: "clear" }, "Vazgeçtim."), "vc-cancel");
        }
        bottomScroll();
    }
    async function request(data) {
        const id = generation;
        try {
            const r = await fetch("/assistant/talk", {
                method: "POST", redirect: "error", cache: "no-store",
                headers: { "Content-Type": "application/json", RequestVerificationToken: csrf },
                body: JSON.stringify(data)
            });
            if (!r.ok) throw new Error();
            const res = await r.json();
            if (generation !== id) return;
            if (res.login || res.disconnected) {
                connection(false);
                auth.hidden = false;
                bottom.hidden = reset.hidden = true;
                catalog = null;
                retire();
                bubble(res.error);
                bottomScroll();
                return;
            }
            return res;
        } catch {
            if (id !== generation) return;
            connection(false);
            bubble(data.action === "confirm" ? "Yanıt alınamadı. Tekrar denemeden önce randevu listenizi kontrol edin." : "Bağlantı kurulamadı. Oturumunuzu kontrol edin veya sayfayı yenileyin.", "vc-error");
            bottomScroll();
        }
    }
    async function run(data, label) {
        if (busy) return;
        busy = true;
        const id = generation;
        retire();
        if (label) bubble(label, "vc-user");
        byId("typing").hidden = false;
        bottomScroll();
        try {
            const res = await request(data);
            if (res) display(res);
        } finally {
            if (generation === id) { busy = false; byId("typing").hidden = true; bottomScroll(); }
        }
    }
    async function open() {
        launch.hidden = true;
        panel.hidden = false;
        launch.setAttribute("aria-expanded", "true");
        byId("min").focus();
        if (catalog || busy || !auth.hidden) return;
        busy = true;
        const id = generation;
        state.textContent = "MCP bağlanıyor…";
        const data = await request({ action: "open" });
        if (id !== generation) return;
        busy = false;
        if (!data?.tools) return;
        catalog = data;
        connection(true);
        mode(data.provider);
        bottom.hidden = reset.hidden = false;
        welcome();
    }
    function minimize() {
        panel.hidden = true;
        launch.hidden = false;
        launch.setAttribute("aria-expanded", "false");
        launch.focus();
    }
    launch.onclick = open;
    byId("min").onclick = minimize;
    byId("close").onclick = () => {
        minimize();
        generation++;
        busy = false;
        retire();
        catalog = null;
        log.replaceChildren();
        question.value = "";
        bottom.hidden = auth.hidden = reset.hidden = byId("typing").hidden = true;
        byId("mode").textContent = "Yerel MCP";
        connection(false);
        request({ action: "close" });
    };
    reset.onclick = async () => {
        if (busy) return;
        question.value = "";
        log.replaceChildren();
        await run({ action: "clear" });
        if (catalog) bubble("Sohbet temizlendi. Yeni bir işlem seçebilirsiniz.");
    };
    bottom.querySelectorAll("[data-task]").forEach(b => b.onclick = async () => {
        if (busy) return;
        if (active) await run({ action: "clear" });
        if (!catalog) return;
        bubble(b.textContent, "vc-user");
        prompt(b.dataset.task);
    });
    send.onsubmit = e => {
        e.preventDefault();
        if (busy || !question.value.trim()) return;
        const message = question.value.trim();
        question.value = "";
        run({ action: "ask", message }, message);
    };
    panel.addEventListener("keydown", e => { if (e.key === "Escape") minimize(); });
    const flag = new URL(location.href).searchParams.get("assistant");
    if (["open", "denied", "offline"].includes(flag)) {
        history.replaceState(null, "", location.pathname);
        if (flag !== "open") bubble(flag === "denied" ? "Kimlik doğrulanamadı. Bilgilerinizi kontrol edin." : "Yerel sunucuya ulaşılamadı.", "vc-error");
        open();
    }
})();
