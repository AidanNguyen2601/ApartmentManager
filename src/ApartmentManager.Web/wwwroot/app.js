// Quản lý chung cư — tiện ích giao diện nhỏ gọi từ Blazor
window.am = {
    // Phím tắt toàn cục: Alt+Shift+M (thu/mở menu), Alt+Shift+E (mở tất cả nhóm), Alt+Shift+C (thu gọn tất cả), Alt+Shift+D (sáng/tối)
    registerShortcuts(dotnet) {
        if (window.__amShortcuts) document.removeEventListener('keydown', window.__amShortcuts);
        window.__amShortcuts = e => {
            if (!e.altKey || !e.shiftKey || e.ctrlKey || e.metaKey) return;
            const k = (e.key || '').toUpperCase();
            if (['M', 'E', 'C', 'D'].includes(k)) {
                e.preventDefault();
                dotnet.invokeMethodAsync('OnShortcut', k);
            }
        };
        document.addEventListener('keydown', window.__amShortcuts);
    },

    // Chế độ tối theo hệ điều hành: trả về trạng thái hiện tại và báo khi đổi
    watchSystemDark(dotnet) {
        const mq = window.matchMedia('(prefers-color-scheme: dark)');
        if (window.__amDark) mq.removeEventListener('change', window.__amDark);
        window.__amDark = e => dotnet.invokeMethodAsync('OnSystemDark', e.matches);
        mq.addEventListener('change', window.__amDark);
        return mq.matches;
    },

    // Tải file do Blazor tạo (CSV báo cáo...)
    download(name, base64, mime) {
        const bin = atob(base64), bytes = new Uint8Array(bin.length);
        for (let i = 0; i < bin.length; i++) bytes[i] = bin.charCodeAt(i);
        const url = URL.createObjectURL(new Blob([bytes], { type: mime || "application/octet-stream" }));
        const a = Object.assign(document.createElement("a"), { href: url, download: name });
        document.body.appendChild(a); a.click(); a.remove();
        setTimeout(() => URL.revokeObjectURL(url), 2000);
    },

    // Cuộn tới một mục (trang Trợ giúp) và cập nhật #mục trên thanh địa chỉ
    scrollToId(id) {
        const el = document.getElementById(id);
        if (!el) return;
        el.scrollIntoView({ behavior: "smooth", block: "start" });
        history.replaceState(null, "", location.pathname + location.search + "#" + id);
        el.classList.add("help-flash"); setTimeout(() => el.classList.remove("help-flash"), 1600);
    },

    clearGridWidths(table) { table?.querySelectorAll("th").forEach(t => { t.style.width = ""; t.style.minWidth = ""; }); },

    // Kéo mép phải tiêu đề cột để đổi độ rộng; thả chuột thì báo độ rộng mới (px) cho Blazor lưu lại
    initGridResize(table, dotnet) {
        if (!table || table.__amResize) return;
        table.__amResize = true;
        table.addEventListener('mousedown', e => {
            const handle = e.target.closest('.am-resizer');
            if (!handle) return;
            e.preventDefault();
            e.stopPropagation();
            const th = handle.closest('th');
            const startX = e.clientX, startW = th.getBoundingClientRect().width;
            document.body.classList.add('am-resizing');
            const move = ev => { th.style.width = th.style.minWidth = Math.max(50, startW + ev.clientX - startX) + 'px'; };
            const up = () => {
                document.removeEventListener('mousemove', move);
                document.removeEventListener('mouseup', up);
                document.body.classList.remove('am-resizing');
                dotnet.invokeMethodAsync('OnColumnResized', th.dataset.col, Math.round(th.getBoundingClientRect().width));
            };
            document.addEventListener('mousemove', move);
            document.addEventListener('mouseup', up);
        });
    }
};
