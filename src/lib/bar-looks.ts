// A bar style is a recipe, not a stylesheet: it names the role each part plays, and frost-bar.css draws
// each role once (html[data-surface], [data-inner], [data-meter]). Add a style here and in
// AppearanceSettings.BarLooks; colors, glass, radius, outline and layout stay the user's own settings.
export interface BarLook {
 surface:'bar'|'islands'|'notch'; // what carries the glass and outline: the whole bar, each group of widgets, or the center
 inner:'soft'|'none';             // surfaces inside it, behind groups and widgets
 meter:'bar'|'number';            // CPU and memory: a level bar (number on hover), or the number itself
 media:'players'|'center';        // what is playing: the player widgets, or beside the clock
}
export const barLooks:Record<string,BarLook>={
 frost:{surface:'bar',inner:'soft',meter:'bar',media:'players'},
 islands:{surface:'islands',inner:'none',meter:'number',media:'players'},
 notch:{surface:'notch',inner:'none',meter:'number',media:'center'},
};
export const barLook=(name?:string):BarLook=>Object.hasOwn(barLooks,name??'')?barLooks[name!]:barLooks.frost;
