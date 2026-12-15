(() => {
    const byId = id => document.getElementById(id);
    const form = byId('booking'), pet = byId('PetId'), service = byId('ServiceId');
    const doctor = byId('VeterinarianId'), date = byId('Date'), grid = byId('slotGrid');
    const status = byId('slotStatus'), summary = byId('bookingSummary');
    let doctorsRequest, slotsRequest;

    function render() {
        const selected = grid.querySelector('input:checked');
        summary.replaceChildren();
        for (const [key, value] of [
            ['Evcil hayvan', byId('petName')?.textContent || pet.selectedOptions?.[0]?.text],
            ['Hizmet, süre ve ücret', service.selectedOptions[0]?.text],
            ['Veteriner hekim', doctor.selectedOptions[0]?.text],
            ['Tarih', date.value.split('-').reverse().join('.')],
            ['Başlangıç ve bitiş', selected?.dataset.interval]]) {
            const title = document.createElement('dt'), item = document.createElement('dd');
            title.textContent = key;
            item.textContent = value || '—';
            summary.append(title, item);
        }
        byId('book').disabled = !(selected && pet.value && doctor.value && service.value);
    }
    async function read(path, params, request) {
        const response = await fetch(path + '?' + new URLSearchParams(params), { signal: request.signal });
        if (!response.ok || response.redirected) throw new Error();
        return response.json();
    }
    function clear(message) {
        slotsRequest?.abort();
        grid.replaceChildren();
        status.textContent = message;
        render();
    }
    async function loadSlots(initial = false) {
        clear('Hekim ve tarih seçin.');
        if (!doctor.value || !date.value) return;
        const current = slotsRequest = new AbortController();
        status.textContent = 'Saatler yükleniyor…';
        try {
            const args = { serviceId: service.value, veterinarianId: doctor.value, date: date.value };
            if (form.dataset.id) args.editingId = form.dataset.id;
            const slots = await read(form.dataset.slots, args, current);
            if (current.signal.aborted) return;
            status.textContent = slots.length ? '' : 'Uygun saat bulunamadı. Başka bir gün veya hekim seçin.';
            for (const slot of slots) {
                const label = document.createElement('label'), input = document.createElement('input');
                input.type = 'radio';
                input.name = 'StartTime';
                input.required = true;
                input.value = slot.value;
                input.checked = initial && slot.value === form.dataset.time;
                const end = [Math.floor(slot.endMinuteOfDay / 60), slot.endMinuteOfDay % 60]
                    .map(n => String(n).padStart(2, '0')).join(':');
                input.dataset.interval = slot.text + ' – ' + end;
                label.append(input, document.createTextNode(slot.text));
                grid.append(label);
            }
            render();
        } catch {
            if (!current.signal.aborted) clear('Saatler alınamadı. Bağlantınızı ve oturumunuzu kontrol edin.');
        }
    }
    async function loadDoctors(initial = false) {
        doctorsRequest?.abort();
        doctor.replaceChildren(new Option('Önce hizmet seçin', ''));
        clear('Önce hizmet seçin.');
        if (!service.value) return;
        const current = doctorsRequest = new AbortController();
        status.textContent = 'Hekimler yükleniyor…';
        try {
            const list = await read(form.dataset.doctors, { serviceId: service.value }, current);
            if (current.signal.aborted) return;
            doctor.replaceChildren(new Option('Hekim seçin', ''));
            for (const vet of list) doctor.add(new Option(vet.name, vet.id));
            if (!list.length) return clear('Bu hizmet için atanmış aktif hekim yok.');
            if (initial) doctor.value = form.dataset.vet;
            if (!doctor.value) doctor.selectedIndex = 0;
            await loadSlots(initial);
        } catch {
            if (!current.signal.aborted) clear('Hekimler alınamadı. Bağlantınızı kontrol edin.');
        }
    }
    service.addEventListener('change', () => loadDoctors());
    doctor.addEventListener('change', () => loadSlots());
    date.addEventListener('change', () => loadSlots());
    form.addEventListener('change', render);
    loadDoctors(true);
})();
