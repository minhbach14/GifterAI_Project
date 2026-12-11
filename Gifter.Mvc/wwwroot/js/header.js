(function () {
    'use strict';
    const app = window.GiftApp;
    const toggle=document.getElementById('menu-toggle');
    const menu=document.getElementById('header-menu');
    const header=document.getElementById('site-header');
    if (!toggle || !menu || !header) return;
    function closeMenu(returnFocus=false) { toggle.setAttribute('aria-expanded', 'false'); menu.classList.remove('is-open'); toggle.setAttribute('aria-label', 'Mở menu'); toggle.innerHTML = app.icon('menu'); if (returnFocus) toggle.focus(); }
    toggle.addEventListener('click', () => { const open = toggle.getAttribute('aria-expanded') !== 'true'; toggle.setAttribute('aria-expanded', String(open)); toggle.setAttribute('aria-label', open ? 'Đóng menu' : 'Mở menu'); menu.classList.toggle('is-open', open); toggle.innerHTML = app.icon(open ? 'close' : 'menu');});
    menu.addEventListener('click', event => { if(event.target.closest('a, button'))closeMenu(); });
    // composedPath survives replacement of the SVG inside the menu button.
    document.addEventListener('click', event => { if(!event.composedPath().includes(header))closeMenu(); });
    document.addEventListener('keydown', event => { if(event.key==='Escape' && menu.classList.contains('is-open'))closeMenu(true); });
    matchMedia('(min-width: 981px)').addEventListener('change', event => { if(event.matches)closeMenu(); });
    const onScroll=() => header.classList.toggle('scrolled',scrollY>16);
    addEventListener('scroll',onScroll,{passive:true}); onScroll();
    document.querySelectorAll('[data-auth]').forEach(button => button.addEventListener('click', () => document.dispatchEvent(new CustomEvent('open-auth',{detail:button.dataset.auth}))));
    document.querySelector('[data-open-pricing]')?.addEventListener('click', () => document.getElementById('pricing-dialog')?.showModal());
  })();
