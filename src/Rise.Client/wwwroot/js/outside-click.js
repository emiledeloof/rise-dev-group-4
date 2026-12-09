// closes a popup (date picker, guest picker, ...) when the user clicks or taps outside of it or presses escape
// a full screen backdrop does not work here, the search bar uses backdrop-filter so a fixed child only covers the bar
// register returns an object with dispose(), call it when the popup closes so the listeners are removed
window.outsideClick = {
    register(element, dotNetRef, methodName) {
        // escapePressed tells .NET to put the focus back on the field, a click outside leaves the focus where the user clicked
        const close = escapePressed => dotNetRef.invokeMethodAsync(methodName, escapePressed);

        // pointerdown instead of click, so dragging from inside the popup to outside does not close it
        const onPointerDown = event => {
            if (!element.contains(event.target)) close(false);
        };

        const onKeyDown = event => {
            if (event.key === 'Escape') close(true);
        };

        document.addEventListener('pointerdown', onPointerDown, true);
        document.addEventListener('keydown', onKeyDown);

        return {
            dispose() {
                document.removeEventListener('pointerdown', onPointerDown, true);
                document.removeEventListener('keydown', onKeyDown);
            }
        };
    }
};
