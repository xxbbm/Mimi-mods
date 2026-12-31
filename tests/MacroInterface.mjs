// Pure checks for both UI bundles. No native input, game or network needed.
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import vm from 'node:vm';

for(const target of ['desktop','browser']){
 const ui=vm.createContext({actions:{},onInput:{},onChange:{},copy:structuredClone});
 for(const file of ['input','macro','recorder',target+'/macro']){
  const name='../ui/'+file+'.js';
  vm.runInContext(readFileSync(new URL(name,import.meta.url),'utf8'),ui,{filename:name});
 }
 const {macroTap,macroTriggerConflict,macroPadConflict}=vm.runInContext(
  '({macroTap,macroTriggerConflict,macroPadConflict})',ui);
 const base=ui.macroDefaults().macros[1];
 const valid=step=>ui.checkMacro({...base,steps:[step]},true)==='';
 for(const name of ['滚轮向上','滚轮向下','Ctrl + 滚轮向上','Shift + Alt + 滚轮向下']){
  assert.equal(macroTap(name,50)[2],0);
  assert.ok(valid([0,name,0]));
  assert.ok(!valid([0,name,50]));
  assert.ok(!valid([1,name,0]));
 }
 assert.equal(macroTap('滚轮按下',150)[2],150);
 assert.ok(!valid([0,'滚轮按下',0]));
 assert.ok(!valid([0,'E',0]));
 assert.ok(!valid([3,'',0]));
 for(const [code,key,want] of [['Numpad1','End','小键盘 1'],['NumpadAdd','+','小键盘 +'],
   ['NumpadEnter','Enter','回车'],['Slash','?','/'],['Backslash','|','\\'],['F24','F24','']]){
  assert.equal(ui.codeName({code,key}),want);
 }
 const one={...base,target:3,exe:'One.exe'};
 const conflict=(a,b)=>macroTriggerConflict(a,[a,b]);
 assert.ok(!conflict(one,{...one,exe:'Two.exe'}));
 assert.ok(conflict(one,{...one,exe:'ONE.EXE'}));
 assert.ok(conflict(one,{...one,exe:'  One  '}));
 assert.ok(!conflict({...one,exe:'Backrooms.exe'},{...one,exe:'Backrooms-Win64-Shipping.exe'}));
 assert.ok(conflict(one,{...base,target:2}));
 assert.ok(conflict(base,{...one,exe:'Backrooms-Win64-Shipping.exe'}));
 assert.ok(conflict({...base,target:1},{...one,exe:'Left4Dead2.exe'}));
 assert.ok(!conflict(base,{...base,target:1}));
 assert.ok(!conflict(base,{...base,trigger:'Shift + F8'}));
 const combo={...base,trigger:'E + 鼠标左键'};
 assert.ok(conflict(combo,{...base,trigger:'Ctrl + E'}));
 assert.ok(conflict({...base,trigger:'鼠标左键'},combo));
 assert.ok(conflict(combo,{...combo}));
 assert.ok(!conflict(combo,base));
 assert.ok(!conflict(base,combo));
 const send=(m,key)=>({...m,steps:[[0,key,30]]});
 assert.ok(ui.checkMacro(send({...base,trigger:'Ctrl + F8'},'F8'),true));
 assert.ok(ui.checkMacro(send(base,'Shift + F8'),true));
 assert.ok(ui.checkMacro(send(combo,'鼠标左键'),true));
 assert.equal(ui.checkMacro(send(combo,'E'),true),'');
 const f9=send({...base,trigger:'F9'},'Ctrl + F8');
 assert.ok(ui.checkMacro(f9,true,[base,f9]));
 assert.equal(ui.checkMacro(f9,true,[one,f9]),'');
 assert.ok(ui.checkMacro({...base,steps:[[1,'A',0],[0,'A',20],[2,'A',0]]},true));
 assert.ok(ui.checkMacro({...base,steps:[[1,'左 Ctrl',0],[1,'右 Ctrl',0],[2,'右 Ctrl',0],[2,'左 Ctrl',0]]},true));
 assert.ok(ui.checkMacro({...base,steps:[[1,'左 Ctrl',0],[2,'右 Ctrl',0]]},true));
 const draft={...base,steps:[[1,'A',0]]};
 assert.equal(ui.checkMacro(draft,false),'');
 assert.ok(ui.checkMacro(draft,true));
 assert.ok(ui.checkMacro({...base,steps:[[1,'Ctrl + A',0],[2,'Ctrl + A',0]]},true));
 assert.ok(ui.checkMacro({...base,steps:[[1,'A',20],[2,'A',0]]},true));
 assert.ok(ui.checkMacro({...base,steps:[[0,'Ctrl + 左 Ctrl',30]]},true));
 assert.ok(!ui.checkMacro({...base,gap:10},true));
 assert.ok(ui.checkMacro({...base,gap:9},true));
 for(const game of ['back','left'])assert.ok(!ui.checkMacro(ui.macroDefaults(game).macros[0],true));
 const pad={dir:1,maps:[[],['F8','左 Shift']]};
 assert.ok(macroPadConflict(base,pad));
 assert.ok(!macroPadConflict({...base,target:1},pad));
 assert.ok(!macroPadConflict(one,pad));
 assert.ok(macroPadConflict({...base,trigger:'F9',steps:[[0,'Shift + Q',10]]},pad));
 console.log('PASS',target,'macro steps, key names, timing, process scopes and pad conflicts');
}
