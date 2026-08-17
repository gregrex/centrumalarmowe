(function () {
  'use strict';
  var state = { data: null, selected: null };
  var root = document.documentElement;
  var incidentList = document.getElementById('incident-list');
  var unitList = document.getElementById('unit-list');
  var mapMarkers = document.getElementById('map-markers');
  var routes = document.getElementById('routes');
  var toast = document.getElementById('toast');

  function element(tag, className, text) { var node = document.createElement(tag); if (className) node.className = className; if (text !== undefined) node.textContent = text; return node; }
  function color(priority) { return priority === 1 ? '#f1423d' : priority === 2 ? '#ffb22d' : '#5a93ff'; }
  function toastMessage(message) { toast.textContent = message; toast.classList.add('show'); window.setTimeout(function () { toast.classList.remove('show'); }, 3000); }
  function selectIncident(incident) { state.selected = incident; document.querySelectorAll('.incident-item').forEach(function (row) { row.classList.toggle('active', row.dataset.id === incident.id); }); document.getElementById('selected-id').textContent = incident.id; document.getElementById('selected-summary').textContent = incident.location + ' • ' + incident.type; document.getElementById('selection-card').innerHTML = ''; var b=element('b', null, incident.id + ' • ' + incident.location); var s=element('span', null, incident.type + ' • PRIORYTET ' + incident.priority); document.getElementById('selection-card').append(b,s); renderMap(); }
  function renderLists() {
    incidentList.replaceChildren(); unitList.replaceChildren();
    document.getElementById('incident-count').textContent = state.data.incidents.length + ' AKTYWNE';
    document.getElementById('unit-count').textContent = state.data.units.filter(function (u) { return u.state === 'W DRODZE'; }).length + ' W DRODZE';
    state.data.incidents.forEach(function (incident) { var row = element('button', 'incident-item'); row.type='button'; row.dataset.id=incident.id; row.style.setProperty('--item-color',color(incident.priority)); row.append(element('span','incident-number',incident.id.replace('ZGŁ. ','')),element('span','incident-location',incident.location),element('span','incident-type',incident.type),element('span','incident-priority','PRIORYTET '+incident.priority)); row.addEventListener('click',function(){selectIncident(incident);}); incidentList.append(row); });
    state.data.units.forEach(function (unit) { var row = element('button','unit-item'); row.type='button'; row.style.setProperty('--item-color','var(--'+unit.color+')'); row.append(element('span','unit-icon',unit.marker)); var info=element('span'); info.append(element('span','unit-name',unit.id),element('span','unit-role',unit.role+' • '+unit.state)); row.append(info,element('span','unit-eta',unit.eta)); row.addEventListener('click',function(){toastMessage(unit.id+' • '+unit.state+' • ETA '+unit.eta);}); unitList.append(row); });
  }
  function marker(x,y,role,title,subtitle,kind) { var button=element('button','map-marker '+kind); button.type='button'; button.style.left=x+'%'; button.style.top=y+'%'; button.style.setProperty('--marker-color','var(--'+role+')'); button.append(element('span','marker-core',kind==='marker-unit'?title.charAt(0):'')); var label=element('span','marker-label'); label.append(element('span',null,title),element('small',null,subtitle)); button.append(label); return button; }
  function renderMap() { mapMarkers.replaceChildren(); routes.replaceChildren(); var selected=state.selected; if(!selected)return; var selectedMarker=marker(selected.x,selected.y,'red',selected.id,selected.location,'marker-incident'); selectedMarker.addEventListener('click',function(){toastMessage(selected.type+' • priorytet '+selected.priority);}); mapMarkers.append(selectedMarker); state.data.units.forEach(function(unit){var line=document.createElementNS('http://www.w3.org/2000/svg','line'); line.setAttribute('x1',unit.x+'%');line.setAttribute('y1',unit.y+'%');line.setAttribute('x2',selected.x+'%');line.setAttribute('y2',selected.y+'%');line.classList.add('route');line.style.setProperty('--route-color','var(--'+unit.color+')');routes.append(line);var unitMarker=marker(unit.x,unit.y,unit.color,unit.id,unit.eta,'marker-unit');unitMarker.addEventListener('click',function(){toastMessage(unit.id+' jest '+unit.state.toLowerCase());});mapMarkers.append(unitMarker);}); }
  async function load() { try { var response=await fetch('/api/ops/dashboard',{signal:AbortSignal.timeout(5000)}); if(!response.ok)throw new Error('HTTP '+response.status); state.data=await response.json(); document.getElementById('city-label').textContent='MIASTO: '+state.data.city.toUpperCase(); document.getElementById('clock-label').textContent=state.data.updatedAt; document.getElementById('system-status').textContent=state.data.status; renderLists(); selectIncident(state.data.incidents[0]); } catch(error) { toastMessage('Nie można pobrać stanu dyżuru: '+error.message); } }
  var settings=document.getElementById('settings-dialog'); document.getElementById('open-settings').addEventListener('click',function(){settings.showModal();});
  function bindRange(inputId, outputId, property) { var input=document.getElementById(inputId), output=document.getElementById(outputId); var saved=localStorage.getItem(inputId); if(saved){input.value=saved;} function apply(){var value=input.value; root.style.setProperty(property,value/100); output.textContent=value+'%'; localStorage.setItem(inputId,value);} input.addEventListener('input',apply);apply(); }
  bindRange('font-scale','font-output','--font-scale'); bindRange('density-scale','density-output','--panel-scale');
  function fullscreen(){ if(document.fullscreenElement){document.exitFullscreen();}else{document.documentElement.requestFullscreen().catch(function(){toastMessage('Przeglądarka zablokowała pełny ekran.');});} }
  document.getElementById('toggle-fullscreen').addEventListener('click',fullscreen); document.getElementById('dialog-fullscreen').addEventListener('click',fullscreen);
  document.querySelectorAll('.dispatch-button').forEach(function(button){button.addEventListener('click',function(){if(!state.selected){return;}toastMessage(button.dataset.action+' wysłani do '+state.selected.location+'.');});});
  load();
}());
