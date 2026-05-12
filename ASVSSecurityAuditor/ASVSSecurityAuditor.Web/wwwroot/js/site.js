document.addEventListener('DOMContentLoaded', function () {
    var alerts = document.querySelectorAll('.alert.alert-dismissible');
    alerts.forEach(function (alert) {
        setTimeout(function () {
            var bsAlert = bootstrap.Alert.getOrCreateInstance(alert);
            bsAlert.close();
        }, 5000);
    });

    if (window.matchMedia('(prefers-reduced-motion: reduce)').matches || !('IntersectionObserver' in window)) {
        return;
    }

    var animatedSelector = [
        '.page-heading',
        '.home-hero',
        '.hero-copy',
        '.hero-console',
        '.value-item',
        '.feature-card',
        '.workflow-panel',
        '.workflow-steps > div',
        '.launch-panel',
        '.action-card',
        '.metric-tile',
        '.severity-card',
        '.asvs-score-card',
        '.finding-category-group',
        '.report-card',
        '.empty-panel',
        '.scan-report-stack > .card'
    ].join(',');

    var animatedElements = Array.prototype.slice.call(document.querySelectorAll(animatedSelector));
    animatedElements.forEach(function (element, index) {
        element.classList.add('motion-ready');
        element.style.setProperty('--motion-index', index % 8);
    });

    var observer = new IntersectionObserver(function (entries) {
        entries.forEach(function (entry) {
            if (!entry.isIntersecting) {
                return;
            }

            entry.target.classList.add('is-visible');
            observer.unobserve(entry.target);
        });
    }, { rootMargin: '0px 0px -8% 0px', threshold: 0.12 });

    animatedElements.forEach(function (element) {
        observer.observe(element);
    });
});
