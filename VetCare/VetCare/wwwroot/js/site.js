document.querySelectorAll('.portal-nav a.nav-link').forEach(link => {
    if (!link.hash && location.pathname === link.pathname) link.setAttribute('aria-current','page');
});
document.querySelectorAll('.table-responsive').forEach(container => {
    container.tabIndex = 0;
    container.setAttribute('role','region');
    container.setAttribute('aria-label','Kayıt tablosu');
});
