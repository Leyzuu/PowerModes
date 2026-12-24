'use strict';
const one = (selector) => document.querySelector(selector);
const all = (selector) => Array.from(document.querySelectorAll(selector));
const menu = one('.hamburger');
function toggleMenu(open) {
  one('nav').classList.toggle('open', open);
  menu.setAttribute('aria-expanded', String(open));
}
menu.addEventListener('click', () => toggleMenu(menu.getAttribute('aria-expanded') !== 'true'));
document.addEventListener('click', e => {
  if (!menu.contains(e.target)) toggleMenu(false);
});
document.addEventListener('keydown', e => {
  if (e.key === 'Escape' && one('nav').classList.contains('open')) {
    toggleMenu(false);
    menu.focus();
  }
});
const dialog = one('#download');
one('[data-download]').addEventListener('click', e => {
  if (typeof dialog.showModal !== 'function' || e.ctrlKey || e.metaKey) return;
  e.preventDefault();
  dialog.showModal();
});
one('[data-close]').onclick = () => dialog.close();
dialog.addEventListener('click', e => {
  if (e.target !== dialog) return;
  const rect = dialog.getBoundingClientRect();
  if (e.clientX < rect.left || e.clientX > rect.right || e.clientY < rect.top || e.clientY > rect.bottom) dialog.close();
});

if (one('.mock')) {
  const mock = one('.mock');
  const [group, laptop, external] = all('.sliders input');
  const setSwitch = (button, on) => button.setAttribute('aria-checked', String(on));
  const isOn = (button) => button.getAttribute('aria-checked') === 'true';
  const messages = [
    'Maximum performance on AC and battery',
    'Full power on AC, balanced on battery',
    'Balanced on AC, efficient on battery'
  ];
  const styles = ['Clear desktop, acrylic when apps are open', 'Transparent background',
    'Frosted glass with a soft tint', 'Blur the wallpaper behind the taskbar', 'Use the Windows taskbar background'];
  function choice(selector, change) {
    const buttons = all(selector + ' button');
    function select(index) {
      buttons.forEach((b,i) => b.setAttribute('aria-pressed', String(i === index)));
      change(index);
    }
    buttons.forEach((button,i) => button.onclick = () => select(i));
    return select;
  }
  const tab = choice('.segments', i => {
    one('#power').hidden = i !== 0;
    one('#task').hidden = i === 0;
  });
  const lab = one('.lab');
  const mode = choice('.modes',i => {
    one('#caption').textContent = messages[i];
  });
  // The small on-screen indicators illustrate selections in this demo only.
  const indicators = all('.screen').map(el=>{
    const overlay = document.createElement('div');
    overlay.className='indicator';
    el.append(overlay);
    return overlay;
  });
  let indicatorTimer;
  function clearIndicators(){
    clearTimeout(indicatorTimer);
    for(const badge of indicators) badge.classList.remove('active');
  }
  all('.modes button,.styles button').forEach(btn=>btn.addEventListener('click',()=>{
    clearIndicators();
    for(const badge of indicators){
      badge.replaceChildren(...Array.from(btn.childNodes,child=>child.cloneNode(true)));
      badge.classList.add('active');
    }
    indicatorTimer=setTimeout(clearIndicators,1450);
  }));
  const style = choice('.styles',i => {
    one('#style-label').textContent = styles[i];
    lab.dataset.style = i;
  });
  const look = choice('.looks',i => mock.classList.toggle('light', i === 1));
  function autoHide(on) {
    setSwitch(one('#auto'), on);
    lab.dataset.hide = on;
  }
  one('#auto').onclick = e => autoHide(!isOn(e.currentTarget));
  let lastButton;
  function screen(name, focus) {
    one('.panel').hidden = name !== 'home';
    one('#project').hidden = name !== 'project';
    one('#settings').hidden = name !== 'settings';
    if (focus) (name === 'home' ? lastButton : one('#'+name+' button')).focus({preventScroll:true});
  }
  all('[data-show]').forEach(button => button.onclick = () => {
    if (button.dataset.show !== 'home') lastButton = button;
    screen(button.dataset.show, true);
  });
  mock.onkeydown = e => {
    if (e.key === 'Escape' && one('.panel').hidden) screen('home',true);
  };
  function paint(slider, mixed = false) {
    slider.style.setProperty('--level', slider.value + '%');
    slider.nextElementSibling.textContent = mixed ? 'Mixed' : slider.value + '%';
    slider.setAttribute('aria-valuetext', mixed ? 'Mixed brightness levels' : slider.value + '%');
  }
  function showSliders() {
    const sync = isOn(one('#sync'));
    one('#allrow').hidden = !sync;
    one('.sliders').classList.toggle('synced',sync);
    laptop.disabled = external.disabled = sync;
    group.value = Math.round((+laptop.value + +external.value)/2);
    paint(group, laptop.value !== external.value);
    paint(laptop);
    paint(external);
    [laptop,external].forEach((input,i) => {
      const label = one(i ? '.readouts span:last-child' : '.readouts span:first-child');
      const off = input.parentElement.hidden;
      label.classList.toggle('off',off);
      label.querySelector('b').textContent = off ? 'Off' : input.value + '%';
      one(i ? '.monitor' : '.laptop').style.setProperty('--value', 0.04 + input.value * 0.014);
    });
  }
  one('#sync').onclick = e => {
    setSwitch(e.currentTarget, !isOn(e.currentTarget));
    showSliders();
  };
  group.oninput = () => {
    laptop.value = external.value = group.value;
    showSliders();
  };
  laptop.oninput = external.oninput = showSliders;
  const layout = choice('.layouts',i => {
    lab.dataset.layout = i;
    laptop.parentElement.hidden = i === 3;
    external.parentElement.hidden = i === 0;
    one('#sync').hidden = i === 3 || i === 0;
    if (one('#sync').hidden) setSwitch(one('#sync'),false);
    showSliders();
  });
  const scan = one('#scan');
  let scanTimer;
  function endScan(){
    clearTimeout(scanTimer);
    scan.classList.remove('spin');
    scan.querySelector('span').textContent = 'Rescan';
    scan.disabled = false;
  }
  scan.onclick = () => {
    scan.disabled = true;
    scan.classList.add('spin');
    scan.querySelector('span').textContent = 'Scan…';
    scanTimer = setTimeout(() => {
      scan.querySelector('span').textContent = one('#sync').hidden ? '1 found' : '2 found';
      scanTimer = setTimeout(endScan,1200);
    },650);
  };
  function reset() {
    clearIndicators();
    endScan();
    screen('home',false);
    tab(0);
    mode(1);
    style(1);
    look(0);
    laptop.value = 78;
    external.value = 64;
    setSwitch(one('#sync'),false);
    autoHide(false);
    layout(2);
  }
  one('#reset').onclick = reset;
  reset();
  mock.hidden = one('.demo-note').hidden = false;
}
