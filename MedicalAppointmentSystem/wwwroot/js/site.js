// Ask for confirmation before submitting any form marked with data-confirm="message"
// (booking, cancelling, deleting). Using an attribute keeps names with quotes from breaking the script.
document.addEventListener('submit', function (e) {
    var message = e.target.getAttribute && e.target.getAttribute('data-confirm');
    if (message && !window.confirm(message)) {
        e.preventDefault();
    }
});
