// smooth scroll to a section of the current page, called by the AnchorLink component
// a plain #hash link is caught by the blazor router, so it does not scroll reliably
window.scrollToSection = id => {
    const reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    document.getElementById(id)?.scrollIntoView({ behavior: reduceMotion ? 'auto' : 'smooth', block: 'start' });
};
