<script lang="ts">
  import type { Snippet } from 'svelte'
  import { many, page, set, t, wish, type Options } from './bridge.svelte'
  import About from './dash/About.svelte'
  import Caption from './dash/Caption.svelte'
  import { settle } from './dash/host'
  import Mark from './dash/Mark.svelte'
  import Menu from './dash/Menu.svelte'
  import MenuButton from './dash/MenuButton.svelte'
  import Select from './dash/Select.svelte'
  import { languages, ltr } from './dash/speech.svelte'
  import Switch from './dash/Switch.svelte'
  import Light from './Light.svelte'
  import Range from './Range.svelte'

  /** Windows itself moves the window by the stretches marked `app-region: drag`. */
  settle({
    name: 'COCKPIT',
    t,
    grab: () => wish({ do: 'drag' }),
    minimize: () => wish({ do: 'minimize' }),
    close: () => close(),
    visit: (value) => wish({ do: 'visit', value }),
    licenses: () => wish({ do: 'licenses' }),
  })

  const s = $derived(page.now)
  let menu = $state.raw<{ x: number; y: number } | null>(null)
  let typing = 0

  const paces = [1, 2, 4, 6, 10]
  type Flag = { [K in keyof Options]: Options[K] extends boolean ? K : never }[keyof Options]

  let typed: string | null = null
  function city(value: string) {
    typed = value.trim()
    clearTimeout(typing)
    typing = setTimeout(done, 700)
  }
  function done() {
    clearTimeout(typing)
    if (typed !== null && typed !== s?.city) set('city', typed)
    typed = null
  }
  function close() {
    done()
    wish({ do: 'close' })
  }
  function key(e: KeyboardEvent) {
    if (['F3', 'F5', 'F7'].includes(e.key) || (e.ctrlKey && ['KeyR', 'KeyP', 'KeyG', 'KeyJ', 'KeyU', 'KeyS', 'KeyF'].includes(e.code))) return e.preventDefault()
    if (e.key !== 'Escape') return
    if (menu) menu = null
    else if (page.about) page.about = false
    else close()
  }
</script>

<svelte:window onkeydown={key} oncontextmenu={(e) => e.preventDefault()} ondragover={(e) => e.preventDefault()} ondrop={(e) => e.preventDefault()} />

{#snippet row(label: string, control: Snippet, hint = '')}
  <div class="set">
    <span class="label"><span>{label}</span>{#if hint}<small>{hint}</small>{/if}</span>
    {@render control()}
  </div>
{/snippet}
{#snippet flag(key: Flag, label: string, hint = '')}
  <div class="set">
    <span class="label"><span>{label}</span>{#if hint}<small>{hint}</small>{/if}</span>
    <Switch {label} on={s![key]} onchange={(v) => set(key, v)} />
  </div>
{/snippet}

{#if s}
  <div class="window">
    <header>
      <MenuButton onopen={(x, y) => (menu = { x, y })} />
      <Mark word="COCKPIT" height={14} />
    </header>
    <main class="scroll">
      <h3 class="group">{t('s_start')}</h3>
      <section>
        {#snippet language()}
          <Select label={t('language')} options={languages} value={s.lang as (typeof languages)[number]['value']} onchange={(value) => wish({ do: 'language', value })} />
        {/snippet}
        {@render row(t('language'), language)}
        <div class="set">
          <span class="label"><span>{t('autostart')}</span></span>
          <Switch
            label={t('autostart')}
            on={s.autostart}
            onchange={(value) => {
              s.autostart = value
              wish({ do: 'autostart', value })
            }}
          />
        </div>
      </section>

      <h3 class="group">{t('s_look')}</h3>
      <section>
        {#snippet hero()}
          <Select
            label={t('s_hero')}
            value={s.hero}
            options={([0, 1, 2, 3, 4] as const).map((value) => ({ value: value as number, label: t(`s_hero_${value}`) }))}
            onchange={(v) => set('hero', v)}
          />
        {/snippet}
        {@render row(t('s_hero'), hero)}
        {#snippet pace()}
          <Select
            label={t('s_pace')}
            value={[...paces].reverse().find((p) => p <= s.pace) ?? 1}
            options={paces.map((value) => ({ value, label: value === 1 ? t('s_pace_1') : many('s_pace_n', value) }))}
            onchange={(v) => set('pace', v)}
          />
        {/snippet}
        {@render row(t('s_pace'), pace)}
        {#snippet smooth()}
          <Select
            label={t('s_smooth')}
            value={s.smooth}
            options={([0, 1, 2] as const).map((value) => ({ value: value as number, label: t(`s_smooth_${value}`) }))}
            onchange={(v) => set('smooth', v)}
          />
        {/snippet}
        {@render row(t('s_smooth'), smooth)}
        {#snippet light()}<Light label={t('s_colour')} other={t('change')} value={s.accent} onchange={(v) => set('accent', v)} />{/snippet}
        {@render row(t('s_colour'), light)}
        {@render flag('detail', t('s_detail'), t('s_detail_hint'))}
        {@render flag('wall', t('s_wall'), t('s_wall_hint'))}
      </section>

      <h3 class="group">{t('s_logo')}</h3>
      <section>
        <div class="set">
          <span class="label file" title={s.logo}><span><bdi>{s.logo || t('s_logo_none')}</bdi></span></span>
          {#if s.logo}<button class="btn plain" onclick={() => wish({ do: 'drop' })}>{t('s_logo_drop')}</button>{/if}
          <button class="btn" onclick={() => wish({ do: 'pick' })}>{t('s_logo_pick')}</button>
        </div>
        {#if page.error}<p class="bad" role="alert">{t('s_logo_bad', { text: page.error })}</p>{/if}
        {#if s.logo}
          {#snippet size()}<Range label={t('s_logo_size')} min={40} max={200} step={5} value={s.logoSize} onchange={(v) => set('logoSize', v)} />{/snippet}
          {@render row(t('s_logo_size'), size)}
        {/if}
      </section>

      <h3 class="group">{t('s_place')}</h3>
      <section>
        {#if s.monitors.length > 1}
          {#snippet monitor()}
            <Select
              label={t('s_monitor')}
              value={s.monitor}
              options={s.monitors.map((m, i) => ({ value: i, label: `${ltr(`${i + 1}: ${m.w}×${m.h}`)}${m.main ? `, ${t('s_main')}` : ''}` }))}
              onchange={(v) => set('monitor', v)}
            />
          {/snippet}
          {@render row(t('s_monitor'), monitor)}
        {/if}
        {#snippet scale()}<Range label={t('s_scale')} min={70} max={100} value={s.scale} onchange={(v) => set('scale', v)} />{/snippet}
        {@render row(t('s_scale'), scale)}
        {#snippet icons()}<Range label={t('s_icons')} min={0} max={20} value={s.icons} onchange={(v) => set('icons', v)} />{/snippet}
        {@render row(t('s_icons'), icons)}
      </section>

      <h3 class="group">{t('s_weather')}</h3>
      <section>
        {#snippet where()}<input class="field city" dir="auto" spellcheck="false" autocomplete="off" aria-label={t('s_city')} value={s.city} oninput={(e) => city(e.currentTarget.value)} />{/snippet}
        {@render row(t('s_city'), where, t('s_city_hint'))}
      </section>
    </main>
  </div>
  <Caption focused={page.focused} />

  {#if page.about}<About version={s.version} onclose={() => (page.about = false)} />{/if}
  {#if menu}
    <Menu
      x={menu.x}
      y={menu.y}
      entries={[{ label: t('about'), run: () => (page.about = true) }, { line: true }, { label: t('quit'), run: () => wish({ do: 'quit' }) }]}
      onclose={() => (menu = null)}
    />
  {/if}
{/if}

<style>
  .window {
    display: flex;
    flex-direction: column;
    height: 100%;
    background:
      linear-gradient(180deg, transparent, var(--panel) 42%),
      var(--facets);
  }
  header {
    position: relative;
    display: flex;
    align-items: center;
    gap: 9px;
    height: 48px;
    flex: none;
    padding-inline: 8px 100px;
    app-region: drag;
    -webkit-app-region: drag;
  }
  header > :global(button) {
    app-region: no-drag;
    -webkit-app-region: no-drag;
  }
  /* the light of the horizon under the title bar, as in the other windows */
  header::after {
    content: '';
    position: absolute;
    inset: auto 0 0;
    height: 1px;
    background: linear-gradient(90deg, var(--line-solid), var(--horizon) 50%, var(--line-solid));
  }
  main {
    flex: 1;
    min-height: 0;
    padding-block: 16px 20px;
    padding-inline: 14px 4px;
  }
  .file {
    color: var(--mute);
  }
  .file > span {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }
  .city {
    width: 220px;
    flex: none;
  }
  .bad {
    padding: 2px 14px 8px;
    color: var(--danger);
  }
</style>
