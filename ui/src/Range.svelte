<script lang="ts">
  /** A row of slanted fins, lit as far as the value goes. */
  let { value, min, max, step = 1, label, onchange }: { value: number; min: number; max: number; step?: number; label: string; onchange: (v: number) => void } = $props()

  const part = $derived((value - min) / (max - min))
</script>

<span class="range" style:--part={part}>
  <span class="fins"></span>
  <span class="fins lit"></span>
  <input type="range" {min} {max} {step} {value} aria-label={label} oninput={(e) => onchange(+e.currentTarget.value)} />
</span>
<span class="num much"><bdi>{value}%</bdi></span>

<style>
  .range {
    position: relative;
    width: 190px;
    height: 32px;
    flex: none;
  }
  .fins {
    position: absolute;
    inset: 8px 4px;
    background: var(--dim);
    opacity: 0.42;
    mask: repeating-linear-gradient(var(--flow), #000 0 2px, transparent 2px 7px);
    transform: skewX(calc(var(--lean) * var(--way)));
    transition: opacity 0.15s;
  }
  .lit {
    background: linear-gradient(var(--flow), var(--sig-0), var(--sig-2) 60%, var(--ink));
    opacity: 1;
    --cut: calc((1 - var(--part)) * 100%);
    clip-path: inset(0 var(--cut) 0 0);
  }
  :global([dir='rtl']) .lit {
    clip-path: inset(0 0 0 var(--cut));
  }
  .range:hover .fins:not(.lit) {
    opacity: 0.62;
  }
  input {
    position: absolute;
    inset: 0;
    width: 100%;
    height: 100%;
    margin: 0;
    opacity: 0;
    cursor: default;
  }
  .range:has(:focus-visible) {
    outline: 1.5px solid var(--sig-2);
    outline-offset: 1px;
  }
  .much {
    min-width: 42px;
    text-align: end;
    color: var(--mute);
  }
</style>
