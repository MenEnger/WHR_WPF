async function showMobileActions(page) {
    const menu = page.getByRole("button", { name: "操作メニュー", exact: true });
    if (await menu.getAttribute("aria-expanded") === "false") await menu.tap();
}

async function tapMobileAction(page, button) {
    await showMobileActions(page);
    await button.tap();
}

module.exports = { showMobileActions, tapMobileAction };
