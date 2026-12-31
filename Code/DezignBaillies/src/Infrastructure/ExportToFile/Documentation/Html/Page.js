"use strict";
(() => {
    const pages = [...document.querySelectorAll("main > *")];
    const links = [...document.querySelectorAll("#contents a")];
    const groups = [...document.querySelectorAll("#contents details")];
    const search = document.getElementById("search");
    const nothing = document.getElementById("nothing");
    const main = document.querySelector("main");

    // The address of the page keeps the sheet, so the Back button of the browser works.
    function show() {
        const page = pages.find(item => `#${item.id}` === location.hash) ?? pages[0];
        for (const item of pages)
            item.classList.toggle("shown", item === page);
        for (const link of links) {
            if (link.hash !== `#${page.id}`) {
                link.removeAttribute("aria-current");
                continue;
            }
            link.setAttribute("aria-current", "page");
            if (!search.value.trim())
                openOnly(link.closest("details"));
            link.scrollIntoView({ block: "nearest" });
        }
        main.scrollTop = 0;
    }

    function openOnly(group) {
        for (const item of groups)
            item.open = item === group;
    }

    // The names are read in the page itself. A column that matches is written under its table.
    const entries = links.map(link => ({
        link,
        name: link.textContent,
        columns: [...document.getElementById(link.hash.slice(1)).querySelectorAll("tbody th")].map(cell => cell.textContent)
    }));

    function find() {
        const words = search.value.toLowerCase().split(/\s+/).filter(word => word);
        const matches = text => words.every(word => text.toLowerCase().includes(word));
        let count = 0;
        for (const { link, name, columns } of entries) {
            const found = words.length ? columns.filter(matches) : [];
            link.hidden = words.length > 0 && !matches(name) && found.length === 0;
            link.style.display = link.hidden ? "none" : "";
            link.querySelector("small")?.remove();
            if (found.length) {
                const detail = document.createElement("small");
                detail.textContent = found.slice(0, 3).join(", ") + (found.length > 3 ? ` and ${found.length - 3} more` : "");
                link.append(detail);
            }
            count += link.hidden ? 0 : 1;
        }
        for (const group of groups) {
            const hasMatch = [...group.querySelectorAll("a")].some(link => !link.hidden);
            group.style.display = hasMatch ? "" : "none";
            group.open = words.length > 0 && hasMatch;
        }
        nothing.hidden = count > 0;
        if (!words.length)
            openOnly(document.querySelector("#contents [aria-current]")?.closest("details") ?? groups[0]);
    }

    // One group is open at a time, except during a search.
    for (const group of groups)
        group.querySelector("summary").addEventListener("click", () => {
            if (!search.value.trim())
                for (const other of groups.filter(item => item !== group))
                    other.open = false;
        });

    // Nobody can unfold a printed page. The parts fold again afterwards.
    let unfolded = [];
    window.addEventListener("beforeprint", () => {
        unfolded = [...document.querySelectorAll("main details:not([open])")];
        for (const part of unfolded)
            part.open = true;
    });
    window.addEventListener("afterprint", () => {
        for (const part of unfolded)
            part.open = false;
    });

    document.documentElement.classList.add("one");
    search.addEventListener("input", find);
    window.addEventListener("hashchange", show);
    find();
    show();
})();
