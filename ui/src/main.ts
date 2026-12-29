import { mount } from 'svelte'
import './dash/theme.css'
import './dash/dash.css'
import App from './App.svelte'

mount(App, { target: document.getElementById('app')! })
