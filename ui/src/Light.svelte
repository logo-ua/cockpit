<script lang="ts">
  /** The colour the instruments are lit with. */
  let { value, label, other, onchange }: { value: string; label: string; other: string; onchange: (v: string) => void } = $props()

  const ready = ['#1c4eff', '#12a4ff', '#0fb8b0', '#1fb866', '#f2a01e', '#ff5245', '#9a55ff']
  const own = $derived(!ready.includes(value.toLowerCase()))
</script>

<span class="row" role="radiogroup" aria-label={label}>
  {#each ready as c (c)}
    <button type="button" role="radio" aria-checked={c === value.toLowerCase()} aria-label={c} style:--c={c} onclick={() => onchange(c)}><i></i></button>
  {/each}
  <label class={['own', own && 'chosen']} title={other} style:--c={own ? value : 'transparent'}>
    <i>{#if !own}<svg viewBox="0 0 12 12"><path d="M6 1.500v9M1.500 6h9" /></svg>{/if}</i>
    <input type="color" value={value.toLowerCase()} aria-label={other} oninput={(e) => onchange(e.currentTarget.value)} />
  </label>
</span>

<style>
  .row {
    display: flex;
    gap: 1px;
  }
  button,
  .own {
    position: relative;
    display: grid;
    width: 29px;
    height: 32px;
    place-items: center;
  }
  i {
    display: grid;
    width: 19px;
    height: 17px;
    place-items: center;
    background: var(--c);
    transform: skewX(calc(var(--lean) * var(--way)));
    transition: box-shadow 0.15s;
  }
  button:hover i,
  .own:hover i {
    box-shadow: 0 0 0 1.5px var(--panel), 0 0 0 3px var(--dim);
  }
  button[aria-checked='true'] i,
  .chosen i {
    box-shadow: 0 0 0 1.5px var(--panel), 0 0 0 3px var(--ink), 0 0 16px 1px var(--c);
  }
  .own:not(.chosen) i {
    border: 1.5px solid var(--dim);
  }
  svg {
    width: 10px;
    transform: skewX(calc(var(--lean) * var(--way) * -1));
    fill: none;
    stroke: var(--mute);
    stroke-width: 1.5;
  }
  input {
    position: absolute;
    inset: 0;
    width: 100%;
    height: 100%;
    opacity: 0;
    cursor: default;
  }
  .own:has(:focus-visible) {
    outline: 1.5px solid var(--sig-2);
  }
</style>
