// On a phone, close the menu after a tap on a link. A file, because the page's
// Content-Security-Policy does not run onclick attributes.
document.addEventListener('click', event => {
    if (event.target.closest('.nav-scrollable')) {
        document.querySelector('.navbar-toggler')?.click();
    }
});
